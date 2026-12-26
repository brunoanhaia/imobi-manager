using System.Net;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Codacy Medium — a future inspection can be scheduled, but not completed before its date,
/// otherwise photo uploads close too early.
/// </summary>
public class VistoriaDataFuturaTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public VistoriaDataFuturaTests(ApiFixture api) => _api = api;

    [Fact]
    public async Task VistoriaFutura_NaoPodeSerRealizadaAntesDaData()
    {
        var admin = await _api.ClienteAdminAsync();
        var agendada = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3).ToString("yyyy-MM-dd");

        var criacao = await admin.PostAsync("/api/contratos/1/vistorias", ApiFixture.Json(new
        {
            tipo = "saida",
            data = agendada,
            itens = new[] { new { comodo = "Sala", descricao = "Pintura nova." } }
        }));
        Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
        var vistoriaId = (await ApiFixture.LerJsonAsync(criacao)).GetProperty("id").GetInt32();

        var adiantada = await admin.PutAsync($"/api/vistorias/{vistoriaId}/realizada",
            ApiFixture.Json(new { observacoesGerais = "Adiantada." }));
        Assert.Equal(HttpStatusCode.Conflict, adiantada.StatusCode);

        var lista = await ApiFixture.GetJsonAsync(admin, "/api/contratos/1/vistorias");
        var status = lista.EnumerateArray().Single(v => v.GetProperty("id").GetInt32() == vistoriaId)
            .GetProperty("status").GetString();
        Assert.Equal("agendada", status);
    }
}
