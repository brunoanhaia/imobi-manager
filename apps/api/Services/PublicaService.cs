using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Storage;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Services;

/// <summary>
/// Consultas da API pública v1 (RF-APIPUB-01): apenas imóveis Disponíveis marcados
/// como PublicarSite, sem dados internos (proprietário, contratos, taxas internas).
/// </summary>
public class PublicaService(AppDbContext db, IFileStorage storage)
{
    private IQueryable<Imovel> BaseQuery => db.Imoveis.AsNoTracking()
        .Include(i => i.Fotos)
        .Where(i => i.Status == StatusImovel.Disponivel && i.PublicarSite);

    public async Task<PagedResult<PublicImovelResumoDto>> ListarAsync(
        string? search, TipoImovel? tipo, decimal? valorDe, decimal? valorAte,
        int? quartosMin, int? pagina, int? tamanho)
    {
        var (pag, tam) = Paging.Normalizar(pagina, tamanho);
        var query = BaseQuery.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var termo = search.Trim().ToLower();
            query = query.Where(i =>
                i.Codigo.ToLower().Contains(termo)
                || i.Bairro.ToLower().Contains(termo)
                || i.Cidade.ToLower().Contains(termo)
                || (i.AnuncioTitulo != null && i.AnuncioTitulo.ToLower().Contains(termo)));
        }
        if (tipo.HasValue) query = query.Where(i => i.TipoImovel == tipo.Value);
        if (valorDe.HasValue) query = query.Where(i => i.ValorAluguel >= valorDe.Value);
        if (valorAte.HasValue) query = query.Where(i => i.ValorAluguel <= valorAte.Value);
        if (quartosMin is > 0) query = query.Where(i => i.Quartos >= quartosMin.Value);

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(i => i.ValorAluguel)
            .Skip((pag - 1) * tam).Take(tam)
            .Select(i => new PublicImovelResumoDto(
                i.Id, i.Codigo,
                i.AnuncioTitulo ?? i.Descricao ?? i.Codigo,
                i.TipoImovel, i.Bairro, i.Cidade, i.Uf,
                i.Quartos, i.Banheiros, i.Vagas, i.AreaUtil,
                i.ValorAluguel, i.ValorCondominio, i.ValorIptu,
                i.Fotos.Where(f => f.Capa).Select(f => (int?)f.Id).FirstOrDefault()
                    ?? i.Fotos.OrderBy(f => f.Ordem).Select(f => (int?)f.Id).FirstOrDefault()))
            .ToListAsync();

        return new PagedResult<PublicImovelResumoDto>(items, pag, tam, total);
    }

    public async Task<PublicImovelDto> ObterAsync(int id)
    {
        var imovel = await BaseQuery.FirstOrDefaultAsync(i => i.Id == id)
            ?? throw new NotFoundException("Imóvel não encontrado ou não publicado no site.");

        return new PublicImovelDto(
            imovel.Id, imovel.Codigo,
            imovel.AnuncioTitulo ?? $"Imóvel em {imovel.Bairro}",
            imovel.AnuncioDescricao ?? imovel.Descricao ?? string.Empty,
            imovel.TipoImovel, imovel.Bairro, imovel.Cidade, imovel.Uf, imovel.CondominioNome,
            imovel.Quartos, imovel.Banheiros, imovel.Vagas,
            imovel.AreaUtil, imovel.AreaTotal,
            imovel.ValorAluguel, imovel.ValorCondominio, imovel.ValorIptu,
            imovel.Fotos.OrderBy(f => f.Ordem).Select(f => f.Id).ToList());
    }

    /// <summary>Ids das fotos (o controller monta as URLs públicas autenticadas por token).</summary>
    public async Task<bool> ImovelPublicadoAsync(int imovelId)
        => await db.Imoveis.AnyAsync(i => i.Id == imovelId && i.PublicarSite && i.Status == StatusImovel.Disponivel);

    /// <summary>
    /// Foto de imóvel publicado em QUALQUER canal (site, Zap/VivaReal ou OLX) —
    /// os crawlers dos portais leem as URLs do feed.
    /// </summary>
    public async Task<(Stream Stream, string ContentType, bool Publicavel)> ObterFotoPublicaAsync(int fotoId)
    {
        var foto = await db.ImovelFotos.AsNoTracking()
            .Include(f => f.Imovel)
            .FirstOrDefaultAsync(f => f.Id == fotoId);

        if (foto?.Imovel is null) return (Stream.Null, string.Empty, false);

        var publicavel = foto.Imovel.Status == StatusImovel.Disponivel
            && (foto.Imovel.PublicarSite || foto.Imovel.PublicarZapVivaReal || foto.Imovel.PublicarOlx);
        if (!publicavel) return (Stream.Null, string.Empty, false);

        var (stream, contentType) = await storage.OpenReadAsync(foto.StorageKey);
        return (stream, contentType, true);
    }
}
