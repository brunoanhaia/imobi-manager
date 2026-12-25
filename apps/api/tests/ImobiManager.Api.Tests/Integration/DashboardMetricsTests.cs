using System.Net;
using System.Text.Json;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Dashboard forecast includes paid installments and cash-basis collections
/// count every payment made in the month regardless of competence.
/// </summary>
public class DashboardMetricsTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public DashboardMetricsTests(ApiFixture api)
    {
        _api = api;
    }

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd");

    [Fact]
    public async Task Receivable_Forecast_And_Cash_Collections_Use_Payment_Month()
    {
        var cliente = await _api.ClienteAdminAsync();
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var compAtual = new DateOnly(hoje.Year, hoje.Month, 1);
        var chaveAtual = $"{compAtual.Year:0000}-{compAtual.Month:00}";

        decimal Bucket(JsonElement dashboard) => dashboard.GetProperty("arrecadacaoUltimos6Meses")
            .EnumerateArray()
            .Single(x => x.GetProperty("competencia").GetString() == chaveAtual)
            .GetProperty("valorArrecadado").GetDecimal();

        var antes = await ApiFixture.GetJsonAsync(cliente, "/api/dashboard");

        var criar = await cliente.PostAsync("/api/contratos", ApiFixture.Json(new
        {
            imovelId = 2,
            dataInicio = Iso(compAtual.AddMonths(-2)),
            dataFim = Iso(compAtual.AddMonths(2).AddDays(-1)),
            diaVencimento = 10,
            valorAluguel = 1000m,
            valorCondominio = 100m,
            valorIptu = 50m,
            taxaAdministracaoPercentual = 8m,
            garantia = "fiador",
            indiceReajuste = "igpm",
            multaRescisoriaAluguais = 3,
            partes = new[]
            {
                new { pessoaId = 3, papel = "locatario" },
                new { pessoaId = 5, papel = "fiador" },
            },
            clausulaIds = new[] { 1, 2, 3, 4, 5, 6, 7, 8 },
            clausulasExtras = "Pets permitidos.",
        }));
        Assert.Equal(HttpStatusCode.Created, criar.StatusCode);
        var contratoId = (await ApiFixture.LerJsonAsync(criar)).GetProperty("id").GetInt32();

        var lista = await ApiFixture.GetJsonAsync(cliente,
            $"/api/mensalidades?contratoId={contratoId}&tamanho=100");
        var items = lista.GetProperty("items").EnumerateArray().ToList();
        var anterior = items.Single(m => m.GetProperty("competencia").GetString() == Iso(compAtual.AddMonths(-1)));
        var atual = items.Single(m => m.GetProperty("competencia").GetString() == Iso(compAtual));

        foreach (var mensalidade in new[] { anterior, atual })
        {
            var baixa = await cliente.PostAsync(
                $"/api/mensalidades/{mensalidade.GetProperty("id").GetInt32()}/baixar",
                ApiFixture.Json(new { formaPagamento = "pix", dataPagamento = Iso(hoje), valorPago = 1150m }));
            Assert.Equal(HttpStatusCode.OK, baixa.StatusCode);
        }

        var depois = await ApiFixture.GetJsonAsync(cliente, "/api/dashboard");

        Assert.Equal(
            antes.GetProperty("receitaMensalPrevista").GetDecimal() + 1150m,
            depois.GetProperty("receitaMensalPrevista").GetDecimal());
        Assert.Equal(
            antes.GetProperty("arrecadadoMesAtual").GetDecimal() + 2300m,
            depois.GetProperty("arrecadadoMesAtual").GetDecimal());
        Assert.Equal(Bucket(antes) + 2300m, Bucket(depois));
    }
}
