using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Pdf;
using ImobiManager.Api.Storage;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Services;

/// <summary>B5 — Vistorias de entrada/saída com laudo em PDF.</summary>
public class VistoriaService(AppDbContext db, IFileStorage storage, VistoriaPdfGenerator pdf, ICurrentUser currentUser)
{
    private static readonly string[] ExtensoesFoto = { ".jpg", ".jpeg", ".png", ".webp" };
    private const long TamanhoMaxFotoBytes = 8 * 1024 * 1024;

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

        if (dto.Itens.Count == 0)
            throw new ValidationException("Registre ao menos um ambiente no laudo (ex.: sala, quartos, cozinha).");
        if (dto.Itens.Any(i => string.IsNullOrWhiteSpace(i.Comodo) || string.IsNullOrWhiteSpace(i.Descricao)))
            throw new ValidationException("Cada item precisa de cômodo e descrição.");
        if (dto.Itens.GroupBy(i => i.Comodo.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new ValidationException("Cada cômodo deve aparecer uma única vez no laudo.");
        if (dto.Tipo == VistoriaTipo.Entrada && dto.Data < contrato.DataInicio)
            throw new ValidationException("A vistoria de entrada não pode ser anterior ao início do contrato.");
        if (dto.Tipo == VistoriaTipo.Saida && dto.Data > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new ValidationException("A vistoria de saída não pode ser agendada no futuro.");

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
        await db.SaveChangesAsync();
        return await ObterAsync(vistoria.Id);
    }

    /// <summary>Marcada como realizada — o laudo fecha com as observações finais.</summary>
    public async Task<VistoriaDto> RealizarAsync(int vistoriaId, RealizarVistoriaDto dto)
    {
        var vistoria = await db.Vistorias.Include(v => v.Itens).FirstOrDefaultAsync(v => v.Id == vistoriaId)
            ?? throw new NotFoundException("Vistoria não encontrada.");

        if (vistoria.Status == VistoriaStatus.Realizada)
            throw new ConflictException("A vistoria já foi realizada.");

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
        var vistoria = await db.Vistorias.Include(v => v.Fotos).FirstOrDefaultAsync(v => v.Id == vistoriaId)
            ?? throw new NotFoundException("Vistoria não encontrada.");
        if (arquivos.Count == 0) throw new ValidationException("Nenhuma foto enviada.");

        var ordemBase = vistoria.Fotos.Count == 0 ? 0 : vistoria.Fotos.Max(f => f.Ordem) + 1;
        var novas = new List<VistoriaFoto>();

        for (var i = 0; i < arquivos.Count; i++)
        {
            var arquivo = arquivos[i];
            var extensao = Path.GetExtension(arquivo.FileName).ToLowerInvariant();
            if (!ExtensoesFoto.Contains(extensao))
                throw new ValidationException($"Foto '{arquivo.FileName}': formato inválido. Aceitos: JPG, PNG ou WEBP.");
            if (arquivo.Length > TamanhoMaxFotoBytes)
                throw new ValidationException($"Foto '{arquivo.FileName}' excede 8 MB.");

            await using var stream = arquivo.OpenReadStream();
            var key = await storage.SaveAsync($"vistorias/{vistoriaId}", arquivo.FileName, stream, arquivo.ContentType);
            var foto = new VistoriaFoto
            {
                VistoriaId = vistoriaId,
                StorageKey = key,
                NomeArquivo = arquivo.FileName,
                Ordem = ordemBase + i,
            };
            novas.Add(foto);
            vistoria.Fotos.Add(foto);
        }

        await db.SaveChangesAsync();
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

    public async Task<(Stream Stream, string ContentType, string NomeArquivo)> ObterFotoAsync(int fotoId)
    {
        var foto = await db.VistoriaFotos.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fotoId)
            ?? throw new NotFoundException("Foto não encontrada.");
        var (stream, contentType) = await storage.OpenReadAsync(foto.StorageKey);
        return (stream, contentType, foto.NomeArquivo);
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
