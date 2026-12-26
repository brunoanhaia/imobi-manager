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
        string? search, TipoImovel? tipo, FinalidadeImovel? finalidade, decimal? valorAluguelDe, decimal? valorAluguelAte,
        decimal? valorVendaDe, decimal? valorVendaAte, int? quartosMin, int? pagina, int? tamanho)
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
        // Interresse do visitante: "alugar" (Locacao) inclui Ambas; "vender" (Venda) inclui Ambas.
        if (finalidade == FinalidadeImovel.Locacao)
            query = query.Where(i => i.Finalidade != FinalidadeImovel.Venda);
        else if (finalidade == FinalidadeImovel.Venda)
            query = query.Where(i => i.Finalidade != FinalidadeImovel.Locacao);
        else if (finalidade.HasValue)
            query = query.Where(i => i.Finalidade == finalidade.Value);
        // Faixas de preço: aplicam apenas a imóveis com o preço correspondente.
        if (valorAluguelDe.HasValue) query = query.Where(i => i.ValorAluguel >= valorAluguelDe.Value);
        if (valorAluguelAte.HasValue) query = query.Where(i => i.ValorAluguel <= valorAluguelAte.Value);
        if (valorVendaDe.HasValue) query = query.Where(i => i.ValorVenda != null && i.ValorVenda >= valorVendaDe.Value);
        if (valorVendaAte.HasValue) query = query.Where(i => i.ValorVenda != null && i.ValorVenda <= valorVendaAte.Value);
        if (quartosMin is > 0) query = query.Where(i => i.Quartos >= quartosMin.Value);

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(i => i.ValorVenda ?? i.ValorAluguel)
            .Skip((pag - 1) * tam).Take(tam)
            .Select(i => new PublicImovelResumoDto(
                i.Id, i.Codigo,
                i.AnuncioTitulo ?? i.Descricao ?? i.Codigo,
                i.TipoImovel, i.Finalidade.ToString().ToLowerInvariant(), i.Bairro, i.Cidade, i.Uf,
                i.Quartos, i.Banheiros, i.Vagas, i.AreaUtil,
                i.Finalidade == FinalidadeImovel.Venda ? null : i.ValorAluguel,
                i.Finalidade == FinalidadeImovel.Locacao ? null : i.ValorVenda,
                i.ValorCondominio, i.ValorIptu,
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
            imovel.TipoImovel, imovel.Finalidade.ToString().ToLowerInvariant(),
            imovel.Bairro, imovel.Cidade, imovel.Uf, imovel.CondominioNome,
            imovel.Quartos, imovel.Banheiros, imovel.Vagas,
            imovel.AreaUtil, imovel.AreaTotal,
            imovel.Finalidade == FinalidadeImovel.Venda ? null : imovel.ValorAluguel,
            imovel.Finalidade == FinalidadeImovel.Locacao ? null : imovel.ValorVenda,
            imovel.ValorCondominio, imovel.ValorIptu,
            imovel.Fotos.OrderBy(f => f.Ordem).Select(f => f.Id).ToList());
    }

    /// <summary>Ids das fotos (o controller monta as URLs públicas autenticadas por token).</summary>
    public async Task<bool> ImovelPublicadoAsync(int imovelId)
        => await db.Imoveis.AnyAsync(i => i.Id == imovelId && i.PublicarSite && i.Status == StatusImovel.Disponivel);

    /// <summary>
    /// Foto de imóvel publicado em QUALQUER canal (site, Zap/VivaReal ou OLX) —
    /// os crawlers dos portais leem as URLs do feed.
    /// </summary>
    public async Task<(Stream Stream, string ContentType, bool Publicavel)> ObterFotoPublicaAsync(int fotoId, CancellationToken ct = default)
    {
        var foto = await db.ImovelFotos.AsNoTracking()
            .Include(f => f.Imovel)
            .FirstOrDefaultAsync(f => f.Id == fotoId, ct);

        if (foto?.Imovel is null) return (Stream.Null, string.Empty, false);

        var publicavel = foto.Imovel.Status == StatusImovel.Disponivel
            && (foto.Imovel.PublicarSite || foto.Imovel.PublicarZapVivaReal || foto.Imovel.PublicarOlx);
        if (!publicavel) return (Stream.Null, string.Empty, false);

        var (stream, contentType) = await storage.OpenReadAsync(foto.StorageKey, ct);
        return (stream, contentType, true);
    }
}
