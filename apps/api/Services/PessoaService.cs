using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ImobiManager.Api.Services;

public class PessoaService(AppDbContext db)
{
    private IQueryable<Pessoa> BaseQuery => db.Pessoas.AsNoTracking();

    private static string? NuloSeVazio(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    public async Task<PagedResult<PessoaResumoDto>> ListarAsync(string? search, PapelPessoa? papel, bool? ativo, int? pagina, int? tamanho)
    {
        var (pag, tam) = Paging.Normalizar(pagina, tamanho);
        var query = BaseQuery.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var termo = search.Trim().ToLower();
            query = query.Where(p => p.Nome.ToLower().Contains(termo)
                || (p.CpfCnpj != null && p.CpfCnpj.Contains(termo))
                || (p.Email != null && p.Email.ToLower().Contains(termo)));
        }
        if (papel is not null and not PapelPessoa.Nenhum)
            query = query.Where(p => (p.Papeis & papel.Value) != 0);
        if (ativo.HasValue)
            query = query.Where(p => p.Ativo == ativo.Value);

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(p => p.CriadoEm)
            .Skip((pag - 1) * tam).Take(tam)
            .Select(p => new PessoaResumoDto(p.Id, p.Nome, p.TipoPessoa, p.CpfCnpj, p.Email, p.Telefone, p.Papeis, p.Ativo))
            .ToListAsync();

        return new PagedResult<PessoaResumoDto>(items, pag, tam, total);
    }

    public async Task<PessoaDto> ObterAsync(int id)
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var pessoa = await BaseQuery
            .Include(p => p.Documentos)
            .FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new NotFoundException("Pessoa não encontrada.");

        var pendencias = DocumentoRules.Pendencias(pessoa.Papeis, pessoa.Documentos, hoje);

        return new PessoaDto(
            pessoa.Id, pessoa.Nome, pessoa.TipoPessoa, pessoa.CpfCnpj, pessoa.Rg, pessoa.OrgaoEmissor,
            pessoa.Nacionalidade, pessoa.EstadoCivil, pessoa.Profissao, pessoa.Email, pessoa.Telefone,
            pessoa.EnderecoLogradouro, pessoa.EnderecoNumero, pessoa.EnderecoComplemento,
            pessoa.EnderecoBairro, pessoa.EnderecoCidade, pessoa.EnderecoUf, pessoa.EnderecoCep,
            pessoa.Papeis, pessoa.Ativo, pessoa.Observacoes, pessoa.CriadoEm,
            pessoa.Documentos.Count, pendencias.Count);
    }

    public async Task<PessoaDto> CriarAsync(CreateUpdatePessoaDto dto)
    {
        var pessoa = new Pessoa();
        Aplicar(pessoa, dto);
        Validar(pessoa);
        await GarantirCpfCnpjUnicoAsync(pessoa);
        db.Pessoas.Add(pessoa);
        await SalvarComCpfUnicoAsync();
        return await ObterAsync(pessoa.Id);
    }

    public async Task<PessoaDto> AtualizarAsync(int id, CreateUpdatePessoaDto dto)
    {
        var pessoa = await db.Pessoas.FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new NotFoundException("Pessoa não encontrada.");
        Aplicar(pessoa, dto);
        Validar(pessoa);
        await GarantirCpfCnpjUnicoAsync(pessoa);
        await SalvarComCpfUnicoAsync();
        return await ObterAsync(pessoa.Id);
    }

    private async Task SalvarComCpfUnicoAsync()
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_pessoas_CpfCnpj"
        })
        {
            throw new ConflictException("Já existe uma pessoa cadastrada com este CPF/CNPJ.");
        }
    }

    private async Task GarantirCpfCnpjUnicoAsync(Pessoa pessoa)
    {
        if (pessoa.CpfCnpj is null) return;
        if (await db.Pessoas.AnyAsync(p => p.CpfCnpj == pessoa.CpfCnpj && p.Id != pessoa.Id))
            throw new ConflictException("Já existe uma pessoa cadastrada com este CPF/CNPJ.");
    }

    /// <summary>Soft delete — bloqueado se a pessoa for parte de contrato ativo.</summary>
    public async Task DesativarAsync(int id)
    {
        var pessoa = await db.Pessoas.FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new NotFoundException("Pessoa não encontrada.");
        if (await db.ContratoPartes.AnyAsync(cp => cp.PessoaId == id && cp.Contrato!.Status == ContratoStatus.Ativo))
            throw new ConflictException("A pessoa é parte de um contrato ativo e não pode ser desativada.");
        if (await db.Imoveis.AnyAsync(i => i.ProprietarioId == id && i.Contratos.Any(c => c.Status == ContratoStatus.Ativo)))
            throw new ConflictException("A pessoa é proprietária de imóvel com contrato ativo e não pode ser desativada.");
        pessoa.Ativo = false;
        await db.SaveChangesAsync();
    }

    private static void Aplicar(Pessoa p, CreateUpdatePessoaDto dto)
    {
        p.Nome = dto.Nome.Trim();
        p.TipoPessoa = dto.TipoPessoa;
        p.CpfCnpj = NuloSeVazio(dto.CpfCnpj);
        p.Rg = NuloSeVazio(dto.Rg);
        p.OrgaoEmissor = NuloSeVazio(dto.OrgaoEmissor);
        p.Nacionalidade = NuloSeVazio(dto.Nacionalidade);
        p.EstadoCivil = NuloSeVazio(dto.EstadoCivil);
        p.Profissao = NuloSeVazio(dto.Profissao);
        p.Email = NuloSeVazio(dto.Email)?.ToLower();
        p.Telefone = NuloSeVazio(dto.Telefone);
        p.EnderecoLogradouro = NuloSeVazio(dto.EnderecoLogradouro);
        p.EnderecoNumero = NuloSeVazio(dto.EnderecoNumero);
        p.EnderecoComplemento = NuloSeVazio(dto.EnderecoComplemento);
        p.EnderecoBairro = NuloSeVazio(dto.EnderecoBairro);
        p.EnderecoCidade = NuloSeVazio(dto.EnderecoCidade);
        p.EnderecoUf = NuloSeVazio(dto.EnderecoUf)?.ToUpper();
        p.EnderecoCep = NuloSeVazio(dto.EnderecoCep);
        p.Papeis = dto.Papeis;
        p.Observacoes = NuloSeVazio(dto.Observacoes);
    }

    private static void Validar(Pessoa p)
    {
        if (string.IsNullOrWhiteSpace(p.Nome))
            throw new ValidationException("O nome é obrigatório.");
        if (!Enum.IsDefined(p.TipoPessoa))
            throw new ValidationException("Tipo de pessoa inválido.");
        if ((p.Papeis & ~(PapelPessoa.Proprietario | PapelPessoa.Locatario | PapelPessoa.Fiador | PapelPessoa.Corretor)) != 0)
            throw new ValidationException("Papel da pessoa inválido.");
        if (p.Email is not null && !EmailValidator.IsSingleAddress(p.Email))
            throw new ValidationException("O e-mail informado é inválido.");

        if (p.CpfCnpj is not null)
        {
            var digitos = DocsValidation.SomenteDigitos(p.CpfCnpj);
            var valido = p.TipoPessoa == TipoPessoa.Fisica
                ? digitos.Length == 11 && DocsValidation.CpfValido(digitos)
                : digitos.Length == 14 && DocsValidation.CnpjValido(digitos);
            if (!valido)
                throw new ValidationException($"O {(p.TipoPessoa == TipoPessoa.Fisica ? "CPF" : "CNPJ")} informado é inválido.");
            p.CpfCnpj = digitos;
        }
        if (p.EnderecoUf is not null && p.EnderecoUf.Length != 2)
            throw new ValidationException("A UF deve ter 2 caracteres.");
    }
}
