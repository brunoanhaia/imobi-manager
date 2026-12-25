using System.Net;
using System.Text.Json;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Contract lifecycle regressions (#23): proportional renewal, 12-month adjust
/// periodicity, and competence-based cancellation on termination.
/// </summary>
public class ContractLifecycleTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public ContractLifecycleTests(ApiFixture api)
    {
        _api = api;
    }

    [Fact]
    public async Task Renew_Rejects_InvalidRange_And_Extends_With_Remaining_Days()
    {
        var client = await _api.ClienteAdminAsync();

        var sameEnd = await client.PostAsync("/api/contratos/1/renovar",
            ApiFixture.Json(new { novaDataFim = "2027-10-04", novoValorAluguel = 3000m }));
        Assert.Equal(HttpStatusCode.BadRequest, sameEnd.StatusCode);

        var before = await ApiFixture.GetJsonAsync(client, "/api/mensalidades?contratoId=1&tamanho=100");
        var beforeCount = before.GetProperty("items").GetArrayLength();

        var resposta = await client.PostAsync("/api/contratos/1/renovar",
            ApiFixture.Json(new { novaDataFim = "2028-10-04", novoValorAluguel = 3000m }));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var contrato = await ApiFixture.LerJsonAsync(resposta);
        Assert.Equal("2028-10-04", contrato.GetProperty("dataFim").GetString());
        Assert.Equal(3000m, contrato.GetProperty("valorAluguel").GetDecimal());

        var after = await ApiFixture.GetJsonAsync(client, "/api/mensalidades?contratoId=1&tamanho=100");
        var items = after.GetProperty("items").EnumerateArray().ToList();
        Assert.True(items.Count > beforeCount);

        var oct2027 = items.Single(m => m.GetProperty("competencia").GetString() == "2027-10-01");
        Assert.Equal(2935.48m, oct2027.GetProperty("valorAluguel").GetDecimal()); // 4 days at 2500 + 27 days at 3000
    }

    [Fact]
    public async Task Adjust_UpdatesOnlyFromCompetence_PreservesProration_And_TerminationKeepsCurrentMonth()
    {
        var client = await _api.ClienteAdminAsync();

        var criar = await client.PostAsync("/api/contratos", ApiFixture.Json(new
        {
            imovelId = 2,
            dataInicio = "2026-01-05",
            dataFim = "2028-01-04",
            diaVencimento = 10,
            valorAluguel = 1000m,
            valorCondominio = 0m,
            valorIptu = 0m,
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
        var contrato = await ApiFixture.LerJsonAsync(criar);
        var contratoId = contrato.GetProperty("id").GetInt32();

        var curto = await client.PostAsync($"/api/contratos/{contratoId}/reajustar",
            ApiFixture.Json(new { competencia = "2026-12-01", percentual = 10m }));
        Assert.Equal(HttpStatusCode.BadRequest, curto.StatusCode);

        var preco = await client.PostAsync($"/api/contratos/{contratoId}/reajustar",
            ApiFixture.Json(new { competencia = "2027-01-01", percentual = 0.001m }));
        Assert.Equal(HttpStatusCode.BadRequest, preco.StatusCode);

        var reajuste = await client.PostAsync($"/api/contratos/{contratoId}/reajustar",
            ApiFixture.Json(new { competencia = "2027-01-01", percentual = 10m }));
        Assert.Equal(HttpStatusCode.OK, reajuste.StatusCode);
        var resultado = await ApiFixture.LerJsonAsync(reajuste);
        Assert.Equal(1000m, resultado.GetProperty("valorAnterior").GetDecimal());
        Assert.Equal(1100m, resultado.GetProperty("valorNovo").GetDecimal());
        Assert.Equal(13, resultado.GetProperty("mensalidadesAtualizadas").GetInt32());

        var depois = await ApiFixture.GetJsonAsync(client, $"/api/mensalidades?contratoId={contratoId}&tamanho=100");
        var items = depois.GetProperty("items").EnumerateArray().ToList();
        var jan2027 = items.Single(m => m.GetProperty("competencia").GetString() == "2027-01-01");
        var jan2028 = items.Single(m => m.GetProperty("competencia").GetString() == "2028-01-01");
        Assert.Equal(1100m, jan2027.GetProperty("valorAluguel").GetDecimal());
        Assert.Equal(141.93m, jan2028.GetProperty("valorAluguel").GetDecimal()); // 4/31 × 1100

        var encerrar = await client.PostAsync($"/api/contratos/{contratoId}/encerrar",
            ApiFixture.Json(new { dataEfetiva = "2026-01-08", motivo = "Rescisão no início do mês" }));
        Assert.Equal(HttpStatusCode.OK, encerrar.StatusCode);
        var encerramento = await ApiFixture.LerJsonAsync(encerrar);
        Assert.Equal(24, encerramento.GetProperty("mensalidadesCanceladas").GetInt32()); // jan/2026 stays

        var finais = await ApiFixture.GetJsonAsync(client, $"/api/mensalidades?contratoId={contratoId}&tamanho=100");
        var jan2026 = finais.GetProperty("items").EnumerateArray()
            .Single(m => m.GetProperty("competencia").GetString() == "2026-01-01");
        Assert.NotEqual("cancelada", jan2026.GetProperty("status").GetString());
    }
}
