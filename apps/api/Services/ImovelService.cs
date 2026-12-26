using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Storage;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ImobiManager.Api.Services;

public class ImovelService(AppDbContext db, IFileStorage storage)
{
    private const long TamanhoMaxFotoBytes = 8 * 1024 * 1024; // 8 MB per photo
    private const int MaxFotosPorLote = 10;

    private static string? NuloSeVazio(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    public async Task<PagedResult<ImovelResumoDto>> ListarAsync(
        string? search, TipoImovel? tipo, StatusImovel? status, FinalidadeImovel? finalidade, int? pagina, int? tamanho)
    {
        var (pag, tam) = Paging.Normalizar(pagina, tamanho);
        var query = db.Imoveis.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var termo = search.Trim().ToLower();
            query = query.Where(i =>
                i.Codigo.ToLower().Contains(termo) ||
                i.Logradouro.ToLower().Contains(termo) ||
                i.Bairro.ToLower().Contains(termo) ||
                i.Cidade.ToLower().Contains(termo));
        }
        if (tipo.HasValue) query = query.Where(i => i.TipoImovel == tipo.Value);
        if (status.HasValue) query = query.Where(i => i.Status == status.Value);
        if (finalidade.HasValue) query = query.Where(i => i.Finalidade == finalidade.Value);

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(i => i.CriadoEm)
            .Skip((pag - 1) * tam).Take(tam)
            .Select(i => new ImovelResumoDto(
                i.Id, i.Codigo, i.TipoImovel, i.Status, i.Finalidade,
                i.Logradouro + ", " + i.Numero, i.Bairro, i.Cidade,
                i.Quartos, i.Vagas, i.ValorAluguel, i.ValorVenda, i.ValorCondominio, i.ValorIptu,
                i.Fotos.Where(f => f.Capa).Select(f => (int?)f.Id).FirstOrDefault()))
            .ToListAsync();

        return new PagedResult<ImovelResumoDto>(items, pag, tam, total);
    }

    public async Task<ImovelDto> ObterAsync(int id)
    {
        var imovel = await db.Imoveis.AsNoTracking()
            .Include(i => i.Proprietario)
            .Include(i => i.Fotos)
            .FirstOrDefaultAsync(i => i.Id == id)
            ?? throw new NotFoundException("Imóvel não encontrado.");

        return new ImovelDto(
            imovel.Id, imovel.Codigo, imovel.TipoImovel, imovel.Status, imovel.Finalidade,
            new PessoaResumoDto(imovel.Proprietario!.Id, imovel.Proprietario.Nome, imovel.Proprietario.TipoPessoa,
                imovel.Proprietario.CpfCnpj, imovel.Proprietario.Email, imovel.Proprietario.Telefone,
                imovel.Proprietario.Papeis, imovel.Proprietario.Ativo),
            imovel.Logradouro, imovel.Numero, imovel.Complemento, imovel.Bairro, imovel.Cidade,
            imovel.Uf, imovel.Cep, imovel.CondominioNome,
            imovel.Quartos, imovel.Banheiros, imovel.Vagas, imovel.AreaUtil, imovel.AreaTotal,
            imovel.ValorAluguel, imovel.ValorVenda, imovel.ValorCondominio, imovel.ValorIptu, imovel.TaxaAdministracaoPercentual,
            imovel.Descricao, imovel.ObservacoesInternas,
            imovel.AnuncioTitulo, imovel.AnuncioDescricao,
            imovel.PublicarZapVivaReal, imovel.PublicarOlx, imovel.PublicarSite,
            imovel.Fotos.OrderBy(f => f.Ordem).Select(f => new FotoDto(f.Id, f.NomeArquivo, f.Ordem, f.Capa)).ToList(),
            imovel.CriadoEm);
    }

    public async Task<ImovelDto> CriarAsync(CreateUpdateImovelDto dto)
    {
        await GarantirProprietarioAsync(dto.ProprietarioId);
        var imovel = new Imovel();
        Aplicar(imovel, dto);
        imovel.Codigo = await ProximoCodigoAsync();
        imovel.Status = StatusImovel.Disponivel;

        db.Imoveis.Add(imovel);
        await db.SaveChangesAsync();
        return await ObterAsync(imovel.Id);
    }

    public async Task<ImovelDto> AtualizarAsync(int id, CreateUpdateImovelDto dto)
    {
        var imovel = await db.Imoveis.FirstOrDefaultAsync(i => i.Id == id)
            ?? throw new NotFoundException("Imóvel não encontrado.");
        if (imovel.ProprietarioId != dto.ProprietarioId)
        {
            // Changing the owner with contracts in place would rewrite historical fiscal reports.
            if (await db.Contratos.AnyAsync(c => c.ImovelId == id))
                throw new ConflictException("Não é possível alterar o proprietário de um imóvel com contratos vinculados.");
            await GarantirProprietarioAsync(dto.ProprietarioId);
        }
        if (imovel.Status == StatusImovel.Locado && dto.Finalidade == FinalidadeImovel.Venda)
            throw new ConflictException("Imóvel locado não pode ter finalidade Venda.");
        Aplicar(imovel, dto);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.CheckViolation })
        {
            // DB trigger closes the race with contract creation (ImovelProprietarioContratosLock).
            throw new ConflictException("Não é possível alterar o proprietário de um imóvel com contratos vinculados.");
        }
        return await ObterAsync(id);
    }

    private async Task GarantirProprietarioAsync(int proprietarioId)
    {
        var proprietario = await db.Pessoas.AsNoTracking().FirstOrDefaultAsync(p => p.Id == proprietarioId)
            ?? throw new ValidationException("Proprietário inexistente.");
        if (!proprietario.Ativo) throw new ValidationException("Proprietário inativo.");
    }

    public async Task<List<FotoDto>> AdicionarFotosAsync(int imovelId, List<IFormFile> arquivos)
    {
        var imovel = await db.Imoveis.Include(i => i.Fotos).FirstOrDefaultAsync(i => i.Id == imovelId)
            ?? throw new NotFoundException("Imóvel não encontrado.");
        if (arquivos.Count == 0) throw new ValidationException("Nenhuma foto enviada.");
        if (arquivos.Count > MaxFotosPorLote)
            throw new ValidationException($"Envie no máximo {MaxFotosPorLote} fotos por vez.");

        // Validate the whole batch before writing anything to storage (no orphan files on a bad item).
        var validados = new List<(byte[] Content, FileKind Kind, string Name)>(arquivos.Count);
        foreach (var arquivo in arquivos)
        {
            var (content, kind) = await FileSignature.ValidateAsync(arquivo, FileSignature.PhotoKinds, TamanhoMaxFotoBytes);
            validados.Add((content, kind, FileSignature.SafeDisplayName(arquivo.FileName)));
        }

        var ordemBase = imovel.Fotos.Count == 0 ? 0 : imovel.Fotos.Max(f => f.Ordem) + 1;
        var novasFotos = new List<ImovelFoto>();
        var savedKeys = new List<string>(validados.Count);

        try
        {
            for (var i = 0; i < validados.Count; i++)
            {
                var (content, kind, name) = validados[i];
                await using var stream = new MemoryStream(content);
                var key = await storage.SaveAsync($"imoveis/{imovelId}", $"foto{FileSignature.Extension(kind)}", stream, FileSignature.ContentType(kind));
                savedKeys.Add(key);

                var foto = new ImovelFoto
                {
                    ImovelId = imovelId,
                    StorageKey = key,
                    NomeArquivo = name,
                    Ordem = ordemBase + i
                };
                novasFotos.Add(foto);
                imovel.Fotos.Add(foto);
            }

            // Primeira foto do imóvel vira capa automaticamente.
            if (!imovel.Fotos.Any(f => f.Capa) && novasFotos.Count > 0)
                novasFotos[0].Capa = true;

            await db.SaveChangesAsync();
        }
        catch
        {
            // A failed DB save must not leave files behind in storage.
            await storage.DeleteAllQuietlyAsync(savedKeys);
            throw;
        }

        return imovel.Fotos.OrderBy(f => f.Ordem)
            .Select(f => new FotoDto(f.Id, f.NomeArquivo, f.Ordem, f.Capa)).ToList();
    }

    public async Task DefinirCapaAsync(int imovelId, int fotoId)
    {
        var imovel = await db.Imoveis.Include(i => i.Fotos).FirstOrDefaultAsync(i => i.Id == imovelId)
            ?? throw new NotFoundException("Imóvel não encontrado.");
        var foto = imovel.Fotos.FirstOrDefault(f => f.Id == fotoId)
            ?? throw new NotFoundException("Foto não encontrada neste imóvel.");
        foreach (var f in imovel.Fotos) f.Capa = f.Id == fotoId;
        await db.SaveChangesAsync();
    }

    public async Task RemoverFotoAsync(int imovelId, int fotoId)
    {
        var foto = await db.ImovelFotos.FirstOrDefaultAsync(f => f.Id == fotoId && f.ImovelId == imovelId)
            ?? throw new NotFoundException("Foto não encontrada neste imóvel.");

        db.ImovelFotos.Remove(foto);
        await db.SaveChangesAsync();

        // Delete the blob only after the row is committed, so a DB failure never breaks the reference.
        try { await storage.DeleteAsync(foto.StorageKey); } catch { /* arquivo órfão não bloqueia a exclusão */ }

        // Se a capa foi removida, promove a próxima.
        var restantes = await db.ImovelFotos.Where(f => f.ImovelId == imovelId).OrderBy(f => f.Ordem).ToListAsync();
        if (restantes.Count > 0 && !restantes.Any(f => f.Capa))
        {
            restantes[0].Capa = true;
            await db.SaveChangesAsync();
        }
    }

    public async Task<(Stream Stream, string ContentType)> ObterFotoAsync(int fotoId, CancellationToken ct = default)
    {
        var foto = await db.ImovelFotos.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fotoId, ct)
            ?? throw new NotFoundException("Foto não encontrada.");
        return await storage.OpenReadAsync(foto.StorageKey, ct);
    }

    private async Task<string> ProximoCodigoAsync()
    {
        var total = await db.Imoveis.CountAsync();
        return $"IM-{total + 1:D5}";
    }

    private static void Aplicar(Imovel i, CreateUpdateImovelDto dto)
    {
        if (!Enum.IsDefined(dto.TipoImovel) || !Enum.IsDefined(dto.Finalidade))
            throw new ValidationException("Tipo ou finalidade do imóvel inválidos.");
        if (string.IsNullOrWhiteSpace(dto.Logradouro) || string.IsNullOrWhiteSpace(dto.Numero)
            || string.IsNullOrWhiteSpace(dto.Bairro) || string.IsNullOrWhiteSpace(dto.Cidade)
            || string.IsNullOrWhiteSpace(dto.Cep))
            throw new ValidationException("Logradouro, número, bairro, cidade e CEP são obrigatórios.");
        if (dto.Uf.Trim().Length != 2)
            throw new ValidationException("A UF deve ter 2 caracteres.");
        if (dto.Quartos < 0 || dto.Banheiros < 0 || dto.Vagas < 0 || dto.AreaUtil < 0 || dto.AreaTotal < 0
            || dto.ValorAluguel < 0 || dto.ValorCondominio < 0 || dto.ValorIptu < 0 || dto.ValorVenda < 0)
            throw new ValidationException("Valores e medidas não podem ser negativos.");
        i.TipoImovel = dto.TipoImovel;
        i.ProprietarioId = dto.ProprietarioId;
        i.Finalidade = dto.Finalidade;
        i.ValorVenda = dto.ValorVenda;
        i.Logradouro = dto.Logradouro.Trim();
        i.Numero = dto.Numero.Trim();
        i.Complemento = NuloSeVazio(dto.Complemento);
        i.Bairro = dto.Bairro.Trim();
        i.Cidade = dto.Cidade.Trim();
        i.Uf = dto.Uf.Trim().ToUpper();
        i.Cep = dto.Cep.Trim();
        i.CondominioNome = NuloSeVazio(dto.CondominioNome);
        i.Quartos = dto.Quartos;
        i.Banheiros = dto.Banheiros;
        i.Vagas = dto.Vagas;
        i.AreaUtil = dto.AreaUtil;
        i.AreaTotal = dto.AreaTotal;
        i.ValorAluguel = dto.ValorAluguel;
        i.ValorCondominio = dto.ValorCondominio;
        i.ValorIptu = dto.ValorIptu;
        i.TaxaAdministracaoPercentual = dto.TaxaAdministracaoPercentual;
        i.Descricao = NuloSeVazio(dto.Descricao);
        i.ObservacoesInternas = NuloSeVazio(dto.ObservacoesInternas);
        i.AnuncioTitulo = NuloSeVazio(dto.AnuncioTitulo);
        i.AnuncioDescricao = NuloSeVazio(dto.AnuncioDescricao);
        i.PublicarZapVivaReal = dto.PublicarZapVivaReal;
        i.PublicarOlx = dto.PublicarOlx;
        i.PublicarSite = dto.PublicarSite;

        if (i.Finalidade is FinalidadeImovel.Locacao or FinalidadeImovel.Ambas && i.ValorAluguel <= 0)
            throw new ValidationException("Imóvel para locação exige valor de aluguel maior que zero.");
        if (i.Finalidade is FinalidadeImovel.Venda or FinalidadeImovel.Ambas && (i.ValorVenda is null or <= 0))
            throw new ValidationException("Imóvel para venda exige preço de venda maior que zero.");
        if (i.TaxaAdministracaoPercentual is < 0 or > 100)
            throw new ValidationException("A taxa de administração deve estar entre 0 e 100%.");
    }
}
