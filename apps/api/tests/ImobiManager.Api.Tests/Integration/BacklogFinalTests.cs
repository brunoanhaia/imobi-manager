using System.Globalization;
using System.Net;
using System.Text;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// B1/B2/B8 — informe de rendimentos (PDF), cobrança simulada com ciclo
/// baixa/estorno e OCR não configurado (501 honesto). Seed: mensalidade 1 paga,
/// 2 atrasada (proprietário João = 1, com recebimentos no ano corrente).
/// </summary>
public class BacklogFinalTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public BacklogFinalTests(ApiFixture api) => _api = api;

    // ------------------------------------------------------------------ B1: informe de rendimentos

    [Fact]
    public async Task InformeDeRendimentos_GeraPdfDoAnoCalendario()
    {
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);
        var ano = DateTime.UtcNow.Year;

        var resposta = await financeiro.GetAsync($"/api/informes?proprietarioId=1&ano={ano}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("application/pdf", resposta.Content.Headers.ContentType?.MediaType);
        var bytes = await resposta.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 5_000, $"PDF pequeno demais: {bytes.Length}");
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public async Task Informe_AnoInvalido_Retorna400()
    {
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        var futuro = await financeiro.GetAsync($"/api/informes?proprietarioId=1&ano={DateTime.UtcNow.Year + 1}");
        Assert.Equal(HttpStatusCode.BadRequest, futuro.StatusCode);

        var antigo = await financeiro.GetAsync("/api/informes?proprietarioId=1&ano=1999");
        Assert.Equal(HttpStatusCode.BadRequest, antigo.StatusCode);
    }

    [Fact]
    public async Task Informe_CorretorNaoPode_Retorna403()
    {
        var corretora = await _api.ClienteAutenticadoAsync(ApiFixture.EmailCorretora, ApiFixture.SenhaCorretora);

        var resposta = await corretora.GetAsync($"/api/informes?proprietarioId=1&ano={DateTime.UtcNow.Year}");

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    // ------------------------------------------------------------------ B2: cobrança simulada

    [Fact]
    public async Task CobrancaPix_SimuladaDeterministicaESegueOBaixa()
    {
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        // Emite PIX para a mensalidade atrasada do seed (id 2).
        var antes = DateOnly.FromDateTime(DateTime.UtcNow);
        var emissao = await financeiro.PostAsync("/api/mensalidades/2/cobranca",
            ApiFixture.Json(new { via = "pix" }));
        var depois = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.Equal(HttpStatusCode.OK, emissao.StatusCode);
        var cobranca = await ApiFixture.LerJsonAsync(emissao);

        Assert.True(cobranca.GetProperty("simulada").GetBoolean(), "gateway inativo → emissão simulada");
        Assert.Equal("Simulado", cobranca.GetProperty("provedor").GetString());
        Assert.StartsWith("000201", cobranca.GetProperty("pixCopiaECola").GetString());
        Assert.Contains("SIMULADA-NAO-PAGAVEL", cobranca.GetProperty("pixCopiaECola").GetString());

        // Arrears days grow with the calendar, so the expected value is computed here from the
        // seeded installment and the documented charges (10% penalty + 1%/month pro rata die).
        // A run that crosses UTC midnight accepts either day, since the server read the clock
        // between the two timestamps.
        var mensalidade = await ApiFixture.GetJsonAsync(financeiro, "/api/mensalidades/2");
        var valorBase = mensalidade.GetProperty("valorTotal").GetDecimal();
        var vencimento = DateOnly.ParseExact(
            mensalidade.GetProperty("vencimento").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var esperados = new[] { antes, depois }
            .Distinct()
            .Select(dia => ValorComEncargos(valorBase, vencimento, dia))
            .ToArray();
        Assert.True(antes > vencimento, "seed installment 2 must be overdue so mora is exercised");
        Assert.Contains(cobranca.GetProperty("valor").GetDecimal(), esperados);

        // A baixa marca a cobrança como paga; o estorno devolve.
        await financeiro.PostAsync("/api/mensalidades/2/baixar", ApiFixture.Json(new { formaPagamento = "pix" }));
        var aposBaixa = await ApiFixture.GetJsonAsync(financeiro, "/api/mensalidades/2/cobrancas");
        Assert.Equal("paga", aposBaixa[0].GetProperty("status").GetString());

        await financeiro.PostAsync("/api/mensalidades/2/estornar", content: null);
        var aposEstorno = await ApiFixture.GetJsonAsync(financeiro, "/api/mensalidades/2/cobrancas");
        Assert.Equal("emitida", aposEstorno[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task CobrancaBoleto_LinhaDigitavelDe47Digitos()
    {
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        var emissao = await financeiro.PostAsync("/api/mensalidades/4/cobranca",
            ApiFixture.Json(new { via = "boleto" }));
        // Mensalidade 4 do seed está pendente (vencimento futuro) → emissão permitida.
        Assert.Equal(HttpStatusCode.OK, emissao.StatusCode);
        var cobranca = await ApiFixture.LerJsonAsync(emissao);

        var linha = cobranca.GetProperty("linhaDigitavel").GetString()!;
        var digitos = linha.Replace(".", "").Replace(" ", "");
        Assert.Equal(47, digitos.Length);
    }

    [Fact]
    public async Task Cobranca_DeMensalidadePaga_Retorna409()
    {
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        // Mensalidade 1 do seed está paga — não faz sentido emitir cobrança.
        var resposta = await financeiro.PostAsync("/api/mensalidades/1/cobranca",
            ApiFixture.Json(new { via = "boleto" }));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact]
    public async Task Cobranca_CorretorNaoPode_Retorna403()
    {
        var corretora = await _api.ClienteAutenticadoAsync(ApiFixture.EmailCorretora, ApiFixture.SenhaCorretora);

        var resposta = await corretora.PostAsync("/api/mensalidades/2/cobranca",
            ApiFixture.Json(new { via = "pix" }));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    // ------------------------------------------------------------------ B8: OCR não configurado

    [Fact]
    public async Task Ocr_SemProvedorConfigurado_Retorna501Honesto()
    {
        var admin = await _api.ClienteAdminAsync();

        // Documento 1 do seed (RG aprovado da Maria).
        var resposta = await admin.PostAsync("/api/documentos/1/ocr", content: null);

        Assert.Equal(HttpStatusCode.NotImplemented, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        Assert.Contains("OCR não configurado", json.GetProperty("title").GetString());
    }

    /// <summary>Installment amount plus the contractual charges: 10% penalty and
    /// 1% per month pro rata die interest, rounded half away from zero like the API.</summary>
    private static decimal ValorComEncargos(decimal valorBase, DateOnly vencimento, DateOnly hoje)
    {
        var dias = hoje.DayNumber - vencimento.DayNumber;
        var multa = Math.Round(valorBase * 0.10m, 2, MidpointRounding.AwayFromZero);
        var juros = Math.Round(valorBase * 0.01m * dias / 30m, 2, MidpointRounding.AwayFromZero);
        return valorBase + multa + juros;
    }
}
