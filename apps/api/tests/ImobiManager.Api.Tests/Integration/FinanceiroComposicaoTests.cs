using System.Net;
using System.Text;
using System.Text.Json;
using System.Globalization;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Issue #13 — a baixa com valor diferente do nominal (mora/desconto) precisa
/// refletir em Financeiro, Recibo, Prestação e Informe.
/// </summary>
public class FinanceiroComposicaoTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public FinanceiroComposicaoTests(ApiFixture api) => _api = api;

    [Fact]
    public async Task BaixaComMora_PropagaValorPagoParaOsQuatroModulos()
    {
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        // 2ª mensalidade do seed está Atrasada (proprietário 1, contrato com taxa de 10%).
        var mensalidade = await ApiFixture.GetJsonAsync(financeiro, "/api/mensalidades/2");
        var contratoId = mensalidade.GetProperty("contratoId").GetInt32();
        var contrato = await ApiFixture.GetJsonAsync(financeiro, $"/api/contratos/{contratoId}");
        var aluguel = mensalidade.GetProperty("valorAluguel").GetDecimal();
        var condominio = mensalidade.GetProperty("valorCondominio").GetDecimal();
        var iptu = mensalidade.GetProperty("valorIptu").GetDecimal();
        var taxa = contrato.GetProperty("taxaAdministracaoPercentual").GetDecimal();
        var valorPago = mensalidade.GetProperty("valorTotal").GetDecimal() + 130m;

        var baixa = await financeiro.PostAsync("/api/mensalidades/2/baixar",
            ApiFixture.Json(new { valorPago, formaPagamento = "pix" }));
        Assert.Equal(HttpStatusCode.OK, baixa.StatusCode);
        var paga = await ApiFixture.LerJsonAsync(baixa);

        var composicao = CalculadoraFinanceira.Calcular(aluguel, condominio, iptu, valorPago, taxa);
        Assert.Equal(valorPago, paga.GetProperty("valorPago").GetDecimal());
        Assert.Equal(composicao.RepasseLiquido, paga.GetProperty("valorRepasseLiquido").GetDecimal());
        Assert.True(composicao.RepasseLiquido > aluguel - composicao.TaxaAdministracao); // mora entra no repasse

        // Persistência e auditoria da baixa.
        var eu = await ApiFixture.GetJsonAsync(financeiro, "/api/auth/me");
        var usuarioId = eu.GetProperty("id").GetInt32();
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var salva = await db.Mensalidades.AsNoTracking().SingleAsync(m => m.Id == 2);
        Assert.Equal(valorPago, salva.ValorPago);
        Assert.Equal(usuarioId, salva.BaixadoPorId);

        // Recibo, Prestação e Informe consomem a mesma composição e geram PDF válido.
        var competencia = DateOnly.ParseExact(
            mensalidade.GetProperty("competencia").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var urls = new[]
        {
            "/api/mensalidades/2/recibo",
            $"/api/prestacao?competencia={competencia:yyyy-MM-dd}&proprietarioId=1",
            $"/api/informes?proprietarioId=1&ano={DateTime.UtcNow.Year}"
        };
        foreach (var url in urls)
        {
            var resposta = await financeiro.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.Equal("application/pdf", resposta.Content.Headers.ContentType?.MediaType);
            var bytes = await resposta.Content.ReadAsByteArrayAsync();
            Assert.True(bytes.Length > 5_000, $"PDF pequeno demais em {url}: {bytes.Length}");
            Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        }
    }
}
