using System.Net;
using System.Text.Json;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>Estorno edge cases found in review: termination boundary, observation length and charge state.</summary>
public class EstornoFinanceiroTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public EstornoFinanceiroTests(ApiFixture api) => _api = api;

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd");

    [Fact]
    public async Task Estorno_RespeitaCompetencia_TruncaObservacao_ECancelaCobrancaQuandoMensalidadeCancelada()
    {
        var admin = await _api.ClienteAdminAsync();
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var compAtual = new DateOnly(hoje.Year, hoje.Month, 1);
        var inicio = compAtual.AddMonths(-2);
        var fim = compAtual.AddMonths(2).AddDays(14);

        var criar = await admin.PostAsync("/api/contratos", ApiFixture.Json(new
        {
            imovelId = 2,
            dataInicio = Iso(inicio),
            dataFim = Iso(fim),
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
        var contratoId = (await ApiFixture.LerJsonAsync(criar)).GetProperty("id").GetInt32();

        async Task<int> MensalidadeId(DateOnly comp)
        {
            var lista = await ApiFixture.GetJsonAsync(admin, $"/api/mensalidades?contratoId={contratoId}&tamanho=100");
            return lista.GetProperty("items").EnumerateArray()
                .Single(m => m.GetProperty("competencia").GetString() == Iso(comp))
                .GetProperty("id").GetInt32();
        }

        async Task<string> CobrancaStatus(int mensalidadeId)
        {
            var cobrancas = await ApiFixture.GetJsonAsync(admin, $"/api/mensalidades/{mensalidadeId}/cobrancas");
            return cobrancas[0].GetProperty("status").GetString()!;
        }

        async Task Emitir(int mensalidadeId)
        {
            var resposta = await admin.PostAsync($"/api/mensalidades/{mensalidadeId}/cobranca",
                ApiFixture.Json(new { via = "boleto" }));
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        }

        async Task Pagar(int mensalidadeId, string? observacao = null)
        {
            object corpo = observacao is null
                ? new { formaPagamento = "pix" }
                : new { formaPagamento = "pix", observacao };
            var resposta = await admin.PostAsync($"/api/mensalidades/{mensalidadeId}/baixar", ApiFixture.Json(corpo));
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        }

        async Task<JsonElement> Estornar(int mensalidadeId)
        {
            var resposta = await admin.PostAsync($"/api/mensalidades/{mensalidadeId}/estornar", null);
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            return await ApiFixture.LerJsonAsync(resposta);
        }

        var atualId = await MensalidadeId(compAtual);
        var proximaId = await MensalidadeId(compAtual.AddMonths(1));

        // 500-char observation + estorno note must fit varchar(500).
        await Emitir(atualId);
        await Pagar(atualId, new string('x', 500));
        var estornada = await Estornar(atualId);
        var observacao = estornada.GetProperty("observacao").GetString()!;
        Assert.True(observacao.Length <= 500);
        Assert.EndsWith($"Estornado em {hoje:dd/MM/yyyy}.", observacao);
        Assert.Equal("emitida", await CobrancaStatus(atualId));

        await Pagar(atualId);
        await Emitir(proximaId);
        await Pagar(proximaId);

        var encerrar = await admin.PostAsync($"/api/contratos/{contratoId}/encerrar",
            ApiFixture.Json(new { dataEfetiva = Iso(compAtual), motivo = "Rescisão no início da competência" }));
        Assert.Equal(HttpStatusCode.OK, encerrar.StatusCode);

        // Same competence as the termination stays payable, even with due date after the termination date.
        var estornoAtual = await Estornar(atualId);
        Assert.NotEqual("cancelada", estornoAtual.GetProperty("status").GetString());
        Assert.Equal("emitida", await CobrancaStatus(atualId));

        // Future competence is cancelled, and so is its paid charge.
        var estornoProxima = await Estornar(proximaId);
        Assert.Equal("cancelada", estornoProxima.GetProperty("status").GetString());
        Assert.Equal("cancelada", await CobrancaStatus(proximaId));
    }
}
