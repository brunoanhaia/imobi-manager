using System.Globalization;
using System.Xml.Linq;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Pdf;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Feeds;

/// <summary>Configuração da API pública v1 e dos feeds (RF-APIPUB-01 / RF-PORT-01).</summary>
public class PublicaOptions
{
    /// <summary>Token do site (server-side, header X-Api-Token).</summary>
    public string Token { get; set; } = string.Empty;
    /// <summary>Token dos crawlers dos portais (feeds e fotos), aceito via header ou ?token=.</summary>
    public string TokenFeeds { get; set; } = string.Empty;
    /// <summary>Base pública usada para montar URLs de fotos nos feeds (ex.: https://imobiliaria.com.br).</summary>
    public string BaseUrl { get; set; } = "http://localhost:5080";
    public int CacheSegundos { get; set; } = 60;
}

public interface IPortalFeedAdapter
{
    string Portal { get; }
    Task<string> GerarXmlAsync();
}

/// <summary>
/// Feed no padrão VRSync (Grupo OLX) — formato aceito por Zap, VivaReal e OLX.
/// Ajustes finos de schema ficam isolados aqui (D8): revalidar contra a documentação
/// oficial do portal no onboarding.
/// </summary>
public class ZapFeedAdapter(AppDbContext db, IOptions<EmpresaOptions> empresa, IOptions<PublicaOptions> publica)
    : IPortalFeedAdapter
{
    public string Portal => "zap";

    public Task<string> GerarXmlAsync() => VrsyncXml.GerarAsync(db, empresa.Value, publica.Value, incluirOlx: false);
}

public class OlxFeedAdapter(AppDbContext db, IOptions<EmpresaOptions> empresa, IOptions<PublicaOptions> publica)
    : IPortalFeedAdapter
{
    public string Portal => "olx";

    public Task<string> GerarXmlAsync() => VrsyncXml.GerarAsync(db, empresa.Value, publica.Value, incluirOlx: true);
}

/// <summary>Constrói o XML VRSync a partir dos imóveis publicados e disponíveis.</summary>
internal static class VrsyncXml
{
    public static async Task<string> GerarAsync(AppDbContext db, EmpresaOptions empresa, PublicaOptions publica, bool incluirOlx)
    {
        var imoveis = await db.Imoveis.AsNoTracking()
            .Include(i => i.Fotos)
            .Where(i => i.Status == StatusImovel.Disponivel
                && (incluirOlx ? i.PublicarOlx : i.PublicarZapVivaReal))
            .OrderBy(i => i.Id)
            .ToListAsync();

        var listagens = imoveis.Select(i => Listagem(i, empresa, publica));

        var doc = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement("Listing", new XElement("Listings", listagens)));

        return doc.Declaration + Environment.NewLine + doc;
    }

    private static XElement Listagem(Imovel i, EmpresaOptions empresa, PublicaOptions publica)
    {
        var fotos = i.Fotos.OrderBy(f => f.Ordem)
            .Select(f => $"{publica.BaseUrl.TrimEnd('/')}/api/publica/v1/fotos/{f.Id}?token={Uri.EscapeDataString(publica.TokenFeeds)}")
            .ToList();

        return new XElement("Listing",
            new XElement("ListingID", i.Codigo),
            new XElement("TransactionType", TransactionTypeVrsync(i.Finalidade)),
            new XElement("Title", Titulo(i)),
            new XElement("Description", AnuncioTexto(i)),
            new XElement("DetailedType", TipoVrsync(i.TipoImovel)),
            new XElement("Location",
                new XElement("Country", "Brasil"),
                new XElement("State", i.Uf),
                new XElement("City", i.Cidade),
                new XElement("Neighborhood", i.Bairro)),
            Precos(i),
            new XElement("PropertyFeatures",
                new XElement("Bedrooms", i.Quartos),
                new XElement("Bathrooms", i.Banheiros),
                new XElement("ParkingSpaces", i.Vagas),
                new XElement("BuiltArea", i.AreaUtil?.ToString("0", CultureInfo.InvariantCulture) ?? string.Empty)),
            new XElement("Media",
                new XElement("Photos",
                    fotos.Select(u => new XElement("Photo", new XAttribute("url", u))))),
            new XElement("Contact",
                new XElement("Name", empresa.Nome),
                new XElement("Email", empresa.Email),
                new XElement("Phone", empresa.Telefone)),
            new XElement("Publisher",
                new XElement("Name", empresa.Nome),
                new XElement("Creci", empresa.Crecci)));
    }

    private static string Titulo(Imovel i)
    {
        if (!string.IsNullOrWhiteSpace(i.AnuncioTitulo)) return i.AnuncioTitulo.Trim();
        var verbo = i.Finalidade == FinalidadeImovel.Venda ? "Venda" : "Aluguel";
        var base_ = $"{verbo} {TipoVrsync(i.TipoImovel)} em {i.Bairro}";
        return base_.Length > 90 ? base_[..90] : base_;
    }

    private static string AnuncioTexto(Imovel i)
        => (!string.IsNullOrWhiteSpace(i.AnuncioDescricao) ? i.AnuncioDescricao : i.Descricao)?.Trim()
           ?? $"Imóvel para locação em {i.Bairro}, {i.Cidade}/{i.Uf}.";

    private static string TipoVrsync(TipoImovel tipo) => tipo switch
    {
        TipoImovel.Apartamento => "Apartment",
        TipoImovel.Casa => "Home",
        TipoImovel.Terreno => "Land",
        TipoImovel.Rural => "Farm",
        _ => "Commercial",
    };

    /// <summary>
    /// RF-PORT-01/venda: TransactionType conforme a finalidade. Ambas vira "Rent|Sale"
    /// (ambos os preços no mesmo anúncio — revalidar aceitação no onboarding do portal).
    /// </summary>
    private static string TransactionTypeVrsync(FinalidadeImovel finalidade) => finalidade switch
    {
        FinalidadeImovel.Venda => "Sale",
        FinalidadeImovel.Ambas => "Rent|Sale",
        _ => "Rent",
    };

    /// <summary>Preços por finalidade: RentalPrice quando locacionável, SalePrice quando vendável.</summary>
    private static XElement Precos(Imovel i)
    {
        var precos = new XElement("Prices");
        if (i.Finalidade is FinalidadeImovel.Locacao or FinalidadeImovel.Ambas)
        {
            precos.Add(new XElement("RentalPrice", i.ValorAluguel.ToString("0.00", CultureInfo.InvariantCulture)));
            precos.Add(new XElement("CondoFee", i.ValorCondominio.ToString("0.00", CultureInfo.InvariantCulture)));
            precos.Add(new XElement("AnnualTax", (i.ValorIptu * 12).ToString("0.00", CultureInfo.InvariantCulture)));
        }
        if (i.Finalidade is FinalidadeImovel.Venda or FinalidadeImovel.Ambas)
        {
            precos.Add(new XElement("SalePrice", (i.ValorVenda ?? 0m).ToString("0.00", CultureInfo.InvariantCulture)));
        }
        return precos;
    }
}

/// <summary>Orquestra os adaptadores de portal (RF-PORT-01).</summary>
public class FeedService(ZapFeedAdapter zap, OlxFeedAdapter olx)
{
    public Task<string> GerarAsync(string portal) => (portal?.ToLowerInvariant()) switch
    {
        "zap" or "zapviva" or "zap-viva" => zap.GerarXmlAsync(),
        "olx" => olx.GerarXmlAsync(),
        _ => throw new ImobiManager.Api.Common.ValidationException(
            "Portal inválido. Feeds disponíveis: zap (Zap+VivaReal) e olx."),
    };
}
