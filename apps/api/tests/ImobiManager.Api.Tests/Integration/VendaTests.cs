using System.Net;
using System.Text.Json;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Venda — finalidade (Locação/Venda/Ambas), valor de venda, bloqueio de contrato de
/// locação em imóvel só-venda, feed VRSync com SalePrice e filtros da API pública.
/// Seed: IM-00002 = Ambas (venda 2.150.000), IM-00003 = Venda (450.000, só OLX).
/// </summary>
public class VendaTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;
    private static readonly string Token = ApiFixture.PublicToken;
    private const string Pub = "/api/publica/v1";

    public VendaTests(ApiFixture api) => _api = api;

    private static object ImovelVenda(decimal valorVenda, bool comAluguel = false) => new
    {
        tipoImovel = "casa",
        proprietarioId = 2,
        logradouro = "Rua dos Ipês",
        numero = "77",
        bairro = "Jardim Europa",
        cidade = "São Paulo",
        uf = "SP",
        cep = "01449-000",
        quartos = 4,
        banheiros = 3,
        vagas = 3,
        areaUtil = 210,
        areaTotal = 400,
        finalidade = comAluguel ? "ambas" : "venda",
        valorAluguel = comAluguel ? 8500 : 0,
        valorVenda,
        valorCondominio = 0,
        valorIptu = 500,
        taxaAdministracaoPercentual = 6,
        descricao = "Casa de alto padrão.",
        publicarZapVivaReal = true,
        publicarOlx = false,
        publicarSite = true,
    };

    [Fact]
    public async Task ImovelVenda_SemValorVenda_Retorna400()
    {
        var admin = await _api.ClienteAdminAsync();

        var corpo = ImovelVenda(0);
        var resposta = await admin.PostAsync("/api/imoveis",
            new StringContent(JsonSerializer.Serialize(corpo), System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        Assert.Contains("venda", json.GetProperty("title").GetString());
    }

    [Fact]
    public async Task ImovelVenda_PublicadoNoSiteComPreçoDeVenda()
    {
        var admin = await _api.ClienteAdminAsync();

        var criacao = await admin.PostAsync("/api/imoveis",
            new StringContent(JsonSerializer.Serialize(ImovelVenda(1690000m)), System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
        var imovel = await ApiFixture.LerJsonAsync(criacao);
        Assert.Equal("venda", imovel.GetProperty("finalidade").GetString());
        Assert.Equal(1690000m, imovel.GetProperty("valorVenda").GetDecimal());

        // Ficha pública: sem aluguel (não é locacionável), com venda.
        var ficha = await ApiFixture.GetJsonAsync(_api.Client(), $"{Pub}/imoveis/{imovel.GetProperty("id").GetInt32()}?token={Token}");
        Assert.Equal("venda", ficha.GetProperty("finalidade").GetString());
        Assert.True(ficha.GetProperty("valorAluguel").ValueKind == JsonValueKind.Null);
        Assert.Equal(1690000m, ficha.GetProperty("valorVenda").GetDecimal());
    }

    [Fact]
    public async Task ContratoDeLocacao_EmImovelSomenteVenda_Retorna409()
    {
        var admin = await _api.ClienteAdminAsync();

        var criacao = await admin.PostAsync("/api/imoveis",
            new StringContent(JsonSerializer.Serialize(ImovelVenda(1690000m)), System.Text.Encoding.UTF8, "application/json"));
        var imovel = await ApiFixture.LerJsonAsync(criacao);
        var imovelId = imovel.GetProperty("id").GetInt32();

        var resposta = await admin.PostAsync("/api/contratos", ApiFixture.Json(new
        {
            imovelId,
            dataInicio = "2027-01-01",
            dataFim = "2027-12-31",
            diaVencimento = 10,
            valorAluguel = 8500,
            garantia = "nenhuma",
            indiceReajuste = "igpm",
            multaRescisoriaAluguais = 3,
            partes = new[] { new { pessoaId = 3, papel = "locatario" } },
            clausulaIds = Array.Empty<int>(),
        }));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        Assert.Contains("venda", json.GetProperty("title").GetString());
    }

    [Fact]
    public async Task ApiPublica_FiltroVender_ListaVendaEAmbas()
    {
        var json = await ApiFixture.GetJsonAsync(_api.Client(), $"{Pub}/imoveis?finalidade=venda&tamanho=50&token={Token}");

        var codigos = json.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("codigo").GetString()).ToList();

        // IM-00002 (ambas) e eventuais vendas criadas pelos testes aparecem; locação-only não.
        Assert.Contains("IM-00002", codigos);
        Assert.DoesNotContain("IM-00001", codigos);
    }

    [Fact]
    public async Task ApiPublica_FiltroAlugar_IncluiAmbasMasExcluiVenda()
    {
        var json = await ApiFixture.GetJsonAsync(_api.Client(), $"{Pub}/imoveis?finalidade=locacao&tamanho=50&token={Token}");

        var finalidades = json.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("finalidade").GetString()).ToList();

        Assert.Contains("ambas", finalidades);   // IM-00002
        Assert.DoesNotContain("venda", finalidades);
    }

    [Fact]
    public async Task FeedZap_ImovelAmbas_TrazSalePriceERentalPrice()
    {
        var xml = await _api.Client().GetStringAsync($"{Pub}/feeds/zap?token={Token}");

        Assert.Contains("<ListingID>IM-00002</ListingID>", xml);
        Assert.Contains("<TransactionType>Rent|Sale</TransactionType>", xml);
        Assert.Contains("<RentalPrice>4200.00</RentalPrice>", xml);
        Assert.Contains("<SalePrice>2150000.00</SalePrice>", xml);
    }

    [Fact]
    public async Task FeedOlx_ImovelSomenteVenda_TrazSalePriceERejeitaContrato()
    {
        var xml = await _api.Client().GetStringAsync($"{Pub}/feeds/olx?token={Token}");

        Assert.Contains("<ListingID>IM-00003</ListingID>", xml);
        Assert.Contains("<TransactionType>Sale</TransactionType>", xml);
        Assert.Contains("<SalePrice>450000.00</SalePrice>", xml);
        Assert.DoesNotContain("<RentalPrice>", xml); // IM-00003 é o único do feed OLX e é venda-only
    }

    [Fact]
    public async Task ContratoDeLocacao_EmImovelAmbas_EPermitido()
    {
        // IM-00002 é Ambas: locação segue funcionando normalmente.
        var admin = await _api.ClienteAdminAsync();

        var resposta = await admin.PostAsync("/api/contratos", ApiFixture.Json(new
        {
            imovelId = 2,
            dataInicio = "2027-02-01",
            dataFim = "2028-01-31",
            diaVencimento = 10,
            valorAluguel = 4200,
            valorCondominio = 0,
            valorIptu = 350,
            taxaAdministracaoPercentual = 8,
            garantia = "fiador",
            indiceReajuste = "igpm",
            multaRescisoriaAluguais = 3,
            partes = new[]
            {
                new { pessoaId = 3, papel = "locatario" },
                new { pessoaId = 5, papel = "fiador" },
            },
            clausulaIds = Array.Empty<int>(),
        }));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
    }
}
