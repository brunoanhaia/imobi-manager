using System.Net;
using System.Net.Http.Headers;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// RF-AUT-03 — endpoints that used to inherit only [Authorize] must reject the
/// read-only Financeiro profile (403) while Admin/Corretor keep access.
/// </summary>
public class RbacEndpointsTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;
    private HttpClient? _financeiro;

    public RbacEndpointsTests(ApiFixture api) => _api = api;

    private async Task<HttpClient> FinanceiroAsync() =>
        _financeiro ??= await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

    // 1x1 transparent PNG with valid IHDR/IDAT/IEND chunks.
    private const string PngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    private static MultipartFormDataContent FotoForm(string nomeArquivo)
    {
        var form = new MultipartFormDataContent();
        var png = new ByteArrayContent(Convert.FromBase64String(PngBase64));
        png.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
        form.Add(png, "arquivos", nomeArquivo);
        return form;
    }

    private static async Task<int> UploadImovelFotoAsync(HttpClient admin)
    {
        var upload = await admin.PostAsync("/api/imoveis/1/fotos", FotoForm("fachada.png"));
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var fotos = await ApiFixture.LerJsonAsync(upload);
        return fotos[0].GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task RemoverFoto_FinanceiroGets403AndPhotoSurvives()
    {
        var admin = await _api.ClienteAdminAsync();
        var fotoId = await UploadImovelFotoAsync(admin);

        var negado = await (await FinanceiroAsync()).DeleteAsync($"/api/imoveis/1/fotos/{fotoId}");
        Assert.Equal(HttpStatusCode.Forbidden, negado.StatusCode);

        var aindaExiste = await admin.GetAsync($"/api/imoveis/fotos/{fotoId}/arquivo");
        Assert.Equal(HttpStatusCode.OK, aindaExiste.StatusCode);

        var remocao = await admin.DeleteAsync($"/api/imoveis/1/fotos/{fotoId}");
        Assert.Equal(HttpStatusCode.NoContent, remocao.StatusCode);
    }

    [Fact]
    public async Task BaixarFotoDeVistoria_FinanceiroGets403()
    {
        var admin = await _api.ClienteAdminAsync();
        var criacao = await admin.PostAsync("/api/contratos/1/vistorias", ApiFixture.Json(new
        {
            tipo = "entrada",
            data = "2026-10-05",
            itens = new[] { new { comodo = "Sala", descricao = "Pintura nova" } },
        }));
        Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
        var vistoriaId = (await ApiFixture.LerJsonAsync(criacao)).GetProperty("id").GetInt32();

        var upload = await admin.PostAsync($"/api/vistorias/{vistoriaId}/fotos", FotoForm("laudo.png"));
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var fotoId = (await ApiFixture.LerJsonAsync(upload))[0].GetProperty("id").GetInt32();

        var negado = await (await FinanceiroAsync()).GetAsync($"/api/vistorias/fotos/{fotoId}/arquivo");
        Assert.Equal(HttpStatusCode.Forbidden, negado.StatusCode);

        var permitido = await admin.GetAsync($"/api/vistorias/fotos/{fotoId}/arquivo");
        Assert.Equal(HttpStatusCode.OK, permitido.StatusCode);
    }

    [Fact]
    public async Task ChecklistEDocumentosDaPessoa_FinanceiroGets403()
    {
        var financeiro = await FinanceiroAsync();

        Assert.Equal(HttpStatusCode.Forbidden,
            (await financeiro.GetAsync("/api/pessoas/1/checklist")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await financeiro.GetAsync("/api/pessoas/1/documentos")).StatusCode);

        // Reading the person record itself stays allowed for Financeiro (RBAC matrix).
        Assert.Equal(HttpStatusCode.OK, (await financeiro.GetAsync("/api/pessoas/1")).StatusCode);

        var corretora = await _api.ClienteAutenticadoAsync(ApiFixture.EmailCorretora, ApiFixture.SenhaCorretora);
        Assert.Equal(HttpStatusCode.OK, (await corretora.GetAsync("/api/pessoas/1/checklist")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await corretora.GetAsync("/api/pessoas/1/documentos")).StatusCode);
    }
}
