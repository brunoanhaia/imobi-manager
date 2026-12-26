using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Lote 3 — regras de negócio adicionadas em #26 (imóvel), #39 (pessoa), #40 (documento/financeiro),
/// #41 (vistoria) e #43 (lead). Cada teste usa o seed recém-criado (fixture por classe).
/// </summary>
public class ValidationBatchTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;
    private static DateOnly Hoje => DateOnly.FromDateTime(DateTime.UtcNow);

    public ValidationBatchTests(ApiFixture api) => _api = api;

    private static object ImovelPayload(int proprietarioId, string cep = "04000-000", decimal valorAluguel = 2500m) => new
    {
        tipoImovel = "apartamento",
        proprietarioId,
        logradouro = "Rua Teste",
        numero = Guid.NewGuid().ToString("N")[..6],
        bairro = "Centro",
        cidade = "São Paulo",
        uf = "SP",
        cep,
        quartos = 2,
        banheiros = 1,
        vagas = 1,
        finalidade = "locacao",
        valorAluguel,
        valorVenda = 0,
        valorCondominio = 0,
        valorIptu = 0,
        taxaAdministracaoPercentual = 10,
        descricao = "Imóvel de teste."
    };

    [Fact]
    public async Task Imovel_AlterarProprietarioComContrato_Retorna409()
    {
        var admin = await _api.ClienteAdminAsync();
        // Imóvel 1 (seed) está locado no contrato 1 — troca de proprietário proibida.
        var resposta = await admin.PutAsync("/api/imoveis/1", ApiFixture.Json(ImovelPayload(proprietarioId: 2)));
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact]
    public async Task Imovel_CepVazioOuValorNegativo_Retorna400()
    {
        var admin = await _api.ClienteAdminAsync();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsync("/api/imoveis", ApiFixture.Json(ImovelPayload(1, cep: " ")))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsync("/api/imoveis", ApiFixture.Json(ImovelPayload(1, valorAluguel: -10m)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsync("/api/imoveis", ApiFixture.Json(ImovelPayload(9999)))).StatusCode);
    }

    [Fact]
    public async Task Pessoa_DesativarProprietarioComContratoAtivo_E_CpfDuplicado_Retornam409()
    {
        var admin = await _api.ClienteAdminAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync("/api/pessoas/1")).StatusCode);

        var resposta = await admin.PostAsync("/api/pessoas", ApiFixture.Json(new
        {
            nome = "Duplicada",
            tipoPessoa = "fisica",
            cpfCnpj = "33366699957",
            papeis = "locatario"
        }));
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact]
    public async Task Documento_AnalisarComStatusInvalido_Retorna400()
    {
        var admin = await _api.ClienteAdminAsync();
        using var form = new MultipartFormDataContent();
        var pdf = new ByteArrayContent(Encoding.ASCII.GetBytes("%PDF-1.4 teste de integração"));
        pdf.Headers.ContentType = MediaTypeHeaderValue.Parse("application/pdf");
        form.Add(pdf, "arquivo", "rg-teste.pdf");
        form.Add(new StringContent("rg"), "tipo");
        var upload = await admin.PostAsync("/api/documentos/pessoa/4", form);
        upload.EnsureSuccessStatusCode();
        var documentoId = (await ApiFixture.LerJsonAsync(upload)).GetProperty("id").GetInt32();

        var invalido = await admin.PutAsync($"/api/documentos/{documentoId}/analisar",
            ApiFixture.Json(new { status = "emAnalise" }));
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);

        var valido = await admin.PutAsync($"/api/documentos/{documentoId}/analisar",
            ApiFixture.Json(new { status = "aprovado", observacao = "Legível (teste)." }));
        Assert.Equal(HttpStatusCode.OK, valido.StatusCode);

        // Reanálise de documento já aprovado continua bloqueada.
        var denovo = await admin.PutAsync($"/api/documentos/{documentoId}/analisar",
            ApiFixture.Json(new { status = "rejeitado", observacao = "Tentativa." }));
        Assert.Equal(HttpStatusCode.Conflict, denovo.StatusCode);
    }

    [Fact]
    public async Task Financeiro_BaixaParcialOuAntesDoContrato_Retorna400()
    {
        var admin = await _api.ClienteAdminAsync();
        var mensalidade = await ApiFixture.GetJsonAsync(admin, "/api/mensalidades/2");
        var total = mensalidade.GetProperty("valorTotal").GetDecimal();

        var parcial = await admin.PostAsync("/api/mensalidades/2/baixar",
            ApiFixture.Json(new { formaPagamento = "pix", valorPago = total - 1m }));
        Assert.Equal(HttpStatusCode.BadRequest, parcial.StatusCode);

        var antes = await admin.PostAsync("/api/mensalidades/2/baixar",
            ApiFixture.Json(new { formaPagamento = "pix", dataPagamento = "2020-01-01" }));
        Assert.Equal(HttpStatusCode.BadRequest, antes.StatusCode);

        var aindaAtrasada = await ApiFixture.GetJsonAsync(admin, "/api/mensalidades/2");
        Assert.Equal("atrasado", aindaAtrasada.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Vistoria_Duplicada_PorTipo_Retorna409()
    {
        var admin = await _api.ClienteAdminAsync();
        var inicio = new DateOnly(Hoje.Year, Hoje.Month, 5).AddMonths(-2);
        object Corpo() => new
        {
            tipo = "entrada",
            data = inicio.ToString("yyyy-MM-dd"),
            itens = new[] { new { comodo = "Sala", descricao = "Pintura nova." } }
        };

        var primeira = await admin.PostAsync("/api/contratos/1/vistorias", ApiFixture.Json(Corpo()));
        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);

        var segunda = await admin.PostAsync("/api/contratos/1/vistorias", ApiFixture.Json(Corpo()));
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);

        // Vistoria antes do início do contrato é rejeitada.
        var anterior = await admin.PostAsync("/api/contratos/1/vistorias", ApiFixture.Json(new
        {
            tipo = "saida",
            data = inicio.AddDays(-5).ToString("yyyy-MM-dd"),
            itens = new[] { new { comodo = "Sala", descricao = "Pintura nova." } }
        }));
        Assert.Equal(HttpStatusCode.BadRequest, anterior.StatusCode);
    }

    [Fact]
    public async Task Vistoria_FotoDepoisDeRealizada_Retorna409()
    {
        var admin = await _api.ClienteAdminAsync();
        var saida = await admin.PostAsync("/api/contratos/1/vistorias", ApiFixture.Json(new
        {
            tipo = "saida",
            data = Hoje.ToString("yyyy-MM-dd"),
            itens = new[] { new { comodo = "Sala", descricao = "Pintura nova." } }
        }));
        Assert.Equal(HttpStatusCode.Created, saida.StatusCode);
        var vistoriaId = (await ApiFixture.LerJsonAsync(saida)).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.OK,
            (await admin.PostAsync($"/api/vistorias/{vistoriaId}/fotos", FotoForm())).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await admin.PutAsync($"/api/vistorias/{vistoriaId}/realizada", ApiFixture.Json(new { observacoesGerais = "OK." }))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsync($"/api/vistorias/{vistoriaId}/fotos", FotoForm())).StatusCode);
    }

    [Fact]
    public async Task Lead_CorretorInativo_Retorna400()
    {
        var admin = await _api.ClienteAdminAsync();
        var criado = await admin.PostAsync("/api/usuarios", ApiFixture.Json(new
        {
            nome = "Corretor Inativo",
            email = $"inativo-{Guid.NewGuid():N}@imobi.test",
            senha = "SenhaInicial123!",
            role = "Corretor"
        }));
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);
        var corretorId = (await ApiFixture.LerJsonAsync(criado)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsync($"/api/usuarios/{corretorId}",
            ApiFixture.Json(new { nome = "Corretor Inativo", role = "Corretor", ativo = false }))).StatusCode);

        var lead = await admin.PostAsync("/api/leads", ApiFixture.Json(new
        {
            nome = "Lead Teste",
            telefone = "(11) 90000-0000",
            mensagem = "Interesse.",
            imovelId = 2,
            origem = "zap"
        }));
        Assert.Equal(HttpStatusCode.Created, lead.StatusCode);
        var leadId = (await ApiFixture.LerJsonAsync(lead)).GetProperty("id").GetInt32();

        var atribuicao = await admin.PutAsync($"/api/leads/{leadId}",
            ApiFixture.Json(new { status = "emAtendimento", corretorResponsavelId = corretorId }));
        Assert.Equal(HttpStatusCode.BadRequest, atribuicao.StatusCode);
    }

    private static MultipartFormDataContent FotoForm(string nome = "foto.png")
    {
        var form = new MultipartFormDataContent();
        var foto = new ByteArrayContent(ApiFixture.PngBytes());
        foto.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
        form.Add(foto, "arquivos", nome);
        return form;
    }
}
