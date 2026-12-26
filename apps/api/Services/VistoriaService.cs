using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Pdf;
using ImobiManager.Api.Storage;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ImobiManager.Api.Services;

/// <summary>B5 — Vistorias de entrada/saída com laudo em PDF.</summary>
public class VistoriaService(AppDbContext db, IFileStorage storage, VistoriaPdfGenerator pdf, ICurrentUser currentUser)
{
    private const long TamanhoMaxFotoBytes = 8 * 1024 * 1024;
    private const int MaxFotosPorLote = 10;

    public async Task<List<VistoriaDto>> ListarPorContratoAsync(int contratoId)
    {
        await GarantirContratoAsync(contratoId);

        var vistorias = await QueryCompleta()
            .Where(v => v.ContratoId == contratoId)
            .OrderByDescending(v => v.Data)
            .ToListAsync();

        return vistorias.Select(ToDto).ToList();
    }

    public async Task<VistoriaDto> ObterAsync(int vistoriaId)
    {
        var vistoria = await QueryCompleta().FirstOrDefaultAsync(v => v.Id == vistoriaId)
            ?? throw new NotFoundException("Vistoria não encontrada.");
        return ToDto(vistoria);
    }

    /// <summary>Agenda a vistoria com os itens do laudo.</summary>
    public async Task<VistoriaDto> CriarAsync(int contratoId, CreateVistoriaDto dto)
    {
        var contrato = await GarantirContratoAsync(contratoId);

        if (!Enum.IsDefined(dto.Tipo)) throw new ValidationException("Tipo de vistoria inválido.");
        if (dto.Itens.Count == 0)
            throw new ValidationException("Registre ao menos um ambiente no laudo (ex.: sala, quartos, cozinha).");
        if (dto.Itens.Any(i => string.IsNullOrWhiteSpace(i.Comodo) || string.IsNullOrWhiteSpace(i.Descricao)))
            throw new ValidationException("Cada item precisa de cômodo e descrição.");
        if (dto.Itens.GroupBy(i => i.Comodo.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new ValidationException("Cada cômodo deve aparecer uma única vez no laudo.");
        if (dto.Tipo == VistoriaTipo.Entrada && contrato.Status != ContratoStatus.Ativo)
            throw new ConflictException("A vistoria de entrada só pode ser agendada em contrato ativo.");
        if (dto.Data < contrato.DataInicio)
            throw new ValidationException("A vistoria não pode ser anterior ao início do contrato.");

        var vistoria = new Vistoria
        {
            ContratoId = contratoId,
            Tipo = dto.Tipo,
            Data = dto.Data,
            ObservacoesGerais = string.IsNullOrWhiteSpace(dto.ObservacoesGerais) ? null : dto.ObservacoesGerais.Trim(),
            AcompanhanteLocatario = string.IsNullOrWhiteSpace(dto.AcompanhanteLocatario) ? null : dto.AcompanhanteLocatario.Trim(),
            RegistradoPorId = currentUser.Id,
            Itens = dto.Itens.Select(i => new VistoriaItem
            {
                Comodo = i.Comodo.Trim(),
                Descricao = i.Descricao.Trim(),
            }).ToList(),
        };

        db.Vistorias.Add(vistoria);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_vistorias_ContratoId_Tipo"
        })
        {
            throw new ConflictException("Já existe uma vistoria deste tipo para o contrato.");
        }
        return await ObterAsync(vistoria.Id);
    }

    /// <summary>Marcada como realizada — o laudo fecha com as observações finais.</summary>
    public async Task<VistoriaDto> RealizarAsync(int vistoriaId, RealizarVistoriaDto dto)
    {
        var vistoria = await db.Vistorias.Include(v => v.Itens).FirstOrDefaultAsync(v => v.Id == vistoriaId)
            ?? throw new NotFoundException("Vistoria não encontrada.");

        if (vistoria.Status == VistoriaStatus.Realizada)
            throw new ConflictException("A vistoria já foi realizada.");
        if (vistoria.Data > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new ConflictException("A vistoria não pode ser realizada antes da data agendada.");

        if (!string.IsNullOrWhiteSpace(dto.ObservacoesGerais))
            vistoria.ObservacoesGerais = dto.ObservacoesGerais.Trim();
        if (!string.IsNullOrWhiteSpace(dto.AcompanhanteLocatario))
            vistoria.AcompanhanteLocatario = dto.AcompanhanteLocatario.Trim();

        vistoria.Status = VistoriaStatus.Realizada;
        vistoria.RealizadaEm = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return await ObterAsync(vistoriaId);
    }

    /// <summary>Anexa fotos ao laudo (mesmas regras das fotos de imóvel).</summary>
    public async Task<List<VistoriaFotoDto>> AdicionarFotosAsync(int vistoriaId, List<IFormFile> arquivos)
    {
        var status = await db.Vistorias.AsNoTracking()
            .Where(v => v.Id == vistoriaId).Select(v => (VistoriaStatus?)v.Status).FirstOrDefaultAsync()
            ?? throw new NotFoundException("Vistoria não encontrada.");
        if (status == VistoriaStatus.Realizada)
            throw new ConflictException("Não é possível anexar fotos a uma vistoria já realizada.");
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

        var vistoria = await db.Vistorias.Include(v => v.Fotos).FirstOrDefaultAsync(v => v.Id == vistoriaId)
            ?? throw new NotFoundException("Vistoria não encontrada.");
        if (vistoria.Status == VistoriaStatus.Realizada)
            throw new ConflictException("Não é possível anexar fotos a uma vistoria já realizada.");

        var ordemBase = vistoria.Fotos.Count == 0 ? 0 : vistoria.Fotos.Max(f => f.Ordem) + 1;
        var novas = new List<VistoriaFoto>();
        var savedKeys = new List<string>(validados.Count);

        try
        {
            for (var i = 0; i < validados.Count; i++)
            {
                var (content, kind, name) = validados[i];
                await using var stream = new MemoryStream(content);
                var key = await storage.SaveAsync($"vistorias/{vistoriaId}", $"foto{FileSignature.Extension(kind)}", stream, FileSignature.ContentType(kind));
                savedKeys.Add(key);
                var foto = new VistoriaFoto
                {
                    VistoriaId = vistoriaId,
                    StorageKey = key,
                    NomeArquivo = name,
                    Ordem = ordemBase + i,
                };
                novas.Add(foto);
                vistoria.Fotos.Add(foto);
            }

            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.CheckViolation })
        {
            // DB trigger closes the race between this upload and RealizarAsync.
            await storage.DeleteAllQuietlyAsync(savedKeys);
            throw new ConflictException("Não é possível anexar fotos a uma vistoria já realizada.");
        }
        catch
        {
            // A failed DB save must not leave files behind in storage.
            await storage.DeleteAllQuietlyAsync(savedKeys);
            throw;
        }

        return vistoria.Fotos.OrderBy(f => f.Ordem)
            .Select(f => new VistoriaFotoDto(f.Id, f.NomeArquivo, f.Ordem)).ToList();
    }

    /// <summary>Laudo em PDF.</summary>
    public byte[] GerarLaudo(int vistoriaId)
    {
        var vistoria = QueryCompleta()
            .FirstOrDefault(v => v.Id == vistoriaId)
            ?? throw new NotFoundException("Vistoria não encontrada.");
        return pdf.Gerar(vistoria);
    }

    public async Task<(Stream Stream, string ContentType)> ObterFotoAsync(int fotoId, CancellationToken ct = default)
    {
        var foto = await db.VistoriaFotos.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fotoId, ct)
            ?? throw new NotFoundException("Foto não encontrada.");
        return await storage.OpenReadAsync(foto.StorageKey, ct);
    }

    private IQueryable<Vistoria> QueryCompleta() => db.Vistorias.AsNoTracking()
        .Include(v => v.Contrato!).ThenInclude(c => c.Imovel!)
        .Include(v => v.Contrato!).ThenInclude(c => c.Partes).ThenInclude(p => p.Pessoa!)
        .Include(v => v.Itens)
        .Include(v => v.Fotos);

    private async Task<Contrato> GarantirContratoAsync(int contratoId)
        => await db.Contratos.AsNoTracking().Include(c => c.Imovel).FirstOrDefaultAsync(c => c.Id == contratoId)
           ?? throw new NotFoundException("Contrato não encontrado.");

    private static VistoriaDto ToDto(Vistoria v)
    {
        var contrato = v.Contrato!;
        var locatario = contrato.Partes.FirstOrDefault(p => p.Papel == PartePapel.Locatario)?.Pessoa?.Nome ?? "—";

        return new VistoriaDto(
            v.Id, v.ContratoId, contrato.Numero,
            $"{contrato.Imovel!.Logradouro}, {contrato.Imovel.Numero}",
            locatario,
            v.Tipo, v.Status, v.Data,
            v.ObservacoesGerais, v.AcompanhanteLocatario,
            v.CriadoEm, v.RealizadaEm,
            v.Itens.OrderBy(i => i.Id).Select(i => new VistoriaItemDto(i.Comodo, i.Descricao)).ToList(),
            v.Fotos.OrderBy(f => f.Ordem).Select(f => new VistoriaFotoDto(f.Id, f.NomeArquivo, f.Ordem)).ToList());
    }
}
