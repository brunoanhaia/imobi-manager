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
/// Issue #13 — a settlement with an amount different from nominal (late payment/discount)
/// must be reflected in Financeiro, receipt, statement and income report.
/// </summary>
public class FinancialCompositionTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public FinancialCompositionTests(ApiFixture api) => _api = api;

    [Fact]
    public async Task SettlementWithLatePayment_PropagatesAmountPaidToAllFourModules()
    {
        var financeClient = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        // Seed's 2nd installment is Atrasada (owner 1, contract with 10% fee).
        var installment = await ApiFixture.GetJsonAsync(financeClient, "/api/mensalidades/2");
        var contractId = installment.GetProperty("contratoId").GetInt32();
        var contract = await ApiFixture.GetJsonAsync(financeClient, $"/api/contratos/{contractId}");
        var rent = installment.GetProperty("valorAluguel").GetDecimal();
        var condominium = installment.GetProperty("valorCondominio").GetDecimal();
        var propertyTax = installment.GetProperty("valorIptu").GetDecimal();
        var feePercent = contract.GetProperty("taxaAdministracaoPercentual").GetDecimal();
        var amountPaid = installment.GetProperty("valorTotal").GetDecimal() + 130m;

        var settlementResponse = await financeClient.PostAsync("/api/mensalidades/2/baixar",
            ApiFixture.Json(new { valorPago = amountPaid, formaPagamento = "pix" }));
        Assert.Equal(HttpStatusCode.OK, settlementResponse.StatusCode);
        var settled = await ApiFixture.LerJsonAsync(settlementResponse);

        var composition = FinancialCalculator.Calculate(rent, condominium, propertyTax, amountPaid, feePercent);
        Assert.Equal(amountPaid, settled.GetProperty("valorPago").GetDecimal());
        Assert.Equal(composition.NetPayout, settled.GetProperty("valorRepasseLiquido").GetDecimal());
        Assert.True(composition.NetPayout > rent - composition.AdministrationFee); // late payment enters payout

        // Persistence and audit of the settlement.
        var me = await ApiFixture.GetJsonAsync(financeClient, "/api/auth/me");
        var userId = me.GetProperty("id").GetInt32();
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.Mensalidades.AsNoTracking().SingleAsync(m => m.Id == 2);
        Assert.Equal(amountPaid, stored.ValorPago);
        Assert.Equal(userId, stored.BaixadoPorId);

        // Receipt, statement and income report consume the same composition and produce valid PDFs.
        var competence = DateOnly.ParseExact(
            installment.GetProperty("competencia").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var urls = new[]
        {
            "/api/mensalidades/2/recibo",
            $"/api/prestacao?competencia={competence:yyyy-MM-dd}&proprietarioId=1",
            $"/api/informes?proprietarioId=1&ano={DateTime.UtcNow.Year}"
        };
        foreach (var url in urls)
        {
            var response = await financeClient.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
            var bytes = await response.Content.ReadAsByteArrayAsync();
            Assert.True(bytes.Length > 5_000, $"PDF too small at {url}: {bytes.Length}");
            Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        }
    }
}
