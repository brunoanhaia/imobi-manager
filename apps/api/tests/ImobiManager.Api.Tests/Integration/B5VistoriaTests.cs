using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// B5 — Vistorias de entrada/saída: agendamento com itens, realização,
/// fotos e laudo em PDF. Contrato do seed: id 1, início 05/10/2026.
/// </summary>
public class B5VistoriaTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public B5VistoriaTests(ApiFixture api) => _api = api;

    private static object Vistoria(string tipo, string data, string comodo = "Sala", string descricao = "Pintura nova, piso em bom estado") => new
    {
        tipo,
        data,
        observacoesGerais = "Nada a declarar.",
        acompanhanteLocatario = "Maria Aparecida Souza",
        itens = new[]
        {
            new { comodo, descricao },
            new { comodo = "Cozinha", descricao = "Armários íntegros; sem infiltrações." },
        },
    };

    [Fact]
    public async Task VistoriaEntrada_ComItens_AgendaNoContrato()
    {
        var admin = await _api.ClienteAdminAsync();

        var resposta = await admin.PostAsync("/api/contratos/1/vistorias",
            ApiFixture.Json(Vistoria("entrada", "2026-10-05")));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var vistoria = await ApiFixture.LerJsonAsync(resposta);
        Assert.Equal("agendada", vistoria.GetProperty("status").GetString());
        Assert.Equal(2, vistoria.GetProperty("itens").GetArrayLength());

        // Ordem de execução do xUnit não é garantida: valida presença, não contagem total.
        var lista = await ApiFixture.GetJsonAsync(admin, "/api/contratos/1/vistorias");
        var ids = lista.EnumerateArray().Select(v => v.GetProperty("id").GetInt32()).ToList();
        Assert.Contains(vistoria.GetProperty("id").GetInt32(), ids);
    }

    [Fact]
    public async Task Vistoria_ComodoDuplicadoOuDataInvalida_Retorna400()
    {
        var admin = await _api.ClienteAdminAsync();

        var duplicada = await admin.PostAsync("/api/contratos/1/vistorias", ApiFixture.Json(new
        {
            tipo = "entrada",
            data = "2026-10-06",
            itens = new[]
            {
                new { comodo = "Sala", descricao = "ok" },
                new { comodo = "sala", descricao = "duplicado com maiúscula diferente" },
            },
        }));
        Assert.Equal(HttpStatusCode.BadRequest, duplicada.StatusCode);

        var antesInicio = await admin.PostAsync("/api/contratos/1/vistorias",
            ApiFixture.Json(Vistoria("entrada", "2026-09-01")));
        Assert.Equal(HttpStatusCode.BadRequest, antesInicio.StatusCode);

        var semItens = await admin.PostAsync("/api/contratos/1/vistorias", ApiFixture.Json(new
        {
            tipo = "entrada",
            data = "2026-10-06",
            itens = Array.Empty<object>(),
        }));
        Assert.Equal(HttpStatusCode.BadRequest, semItens.StatusCode);
    }

    [Fact]
    public async Task Vistoria_RealizadaComFotos_GeraLaudoPdf()
    {
        var admin = await _api.ClienteAdminAsync();

        // Vistoria de saída hoje.
        var criacao = await admin.PostAsync("/api/contratos/1/vistorias",
            ApiFixture.Json(Vistoria("saida", DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"))));
        Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
        var vistoria = await ApiFixture.LerJsonAsync(criacao);
        var id = vistoria.GetProperty("id").GetInt32();

        // Anexa foto (PNG real; o Content-Type do cliente é forjado e deve ser ignorado).
        using var form = new MultipartFormDataContent();
        var png = new ByteArrayContent(ApiFixture.PngBytes());
        png.Headers.ContentType = MediaTypeHeaderValue.Parse("text/html");
        form.Add(png, "arquivos", "vistoria.png");

        var upload = await admin.PostAsync($"/api/vistorias/{id}/fotos", form);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var fotos = await ApiFixture.LerJsonAsync(upload);
        Assert.Equal(1, fotos.GetArrayLength());
        var fotoId = fotos[0].GetProperty("id").GetInt32();

        // Download: tipo derivado dos magic bytes, nome determinístico e sem MIME sniffing.
        var arquivo = await admin.GetAsync($"/api/vistorias/fotos/{fotoId}/arquivo");
        Assert.Equal(HttpStatusCode.OK, arquivo.StatusCode);
        Assert.Equal("image/png", arquivo.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", arquivo.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains($"foto-{fotoId}.png", arquivo.Content.Headers.ContentDisposition?.ToString());

        // Marca como realizada.
        var realizada = await admin.PutAsync($"/api/vistorias/{id}/realizada",
            ApiFixture.Json(new { observacoesGerais = "Imóvel devolvido em bom estado, exceto arranjo na parede do quarto." }));
        Assert.Equal(HttpStatusCode.OK, realizada.StatusCode);

        // Repetir é conflito.
        var repetida = await admin.PutAsync($"/api/vistorias/{id}/realizada",
            ApiFixture.Json(new { }));
        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);

        // Laudo em PDF com a nova situação.
        var laudo = await admin.GetAsync($"/api/vistorias/{id}/pdf");
        Assert.Equal(HttpStatusCode.OK, laudo.StatusCode);
        var bytes = await laudo.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 3_000, $"PDF pequeno demais: {bytes.Length}");
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public async Task Vistoria_FinanceiroNaoPode_Retorna403()
    {
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        var resposta = await financeiro.GetAsync("/api/contratos/1/vistorias");

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }
}
