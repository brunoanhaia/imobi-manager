using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>Issue #34: declarative DTO validation returns 400 (not 500) for oversized/invalid payloads.</summary>
public class DtoValidationTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public DtoValidationTests(ApiFixture api) => _api = api;

    private static object Imovel(decimal valorCondominio = 0, object? tipoImovel = null) => new
    {
        tipoImovel = tipoImovel ?? "apartamento",
        proprietarioId = 1,
        logradouro = "Rua Validação dos Testes",
        numero = "10",
        bairro = "Vila Teste",
        cidade = "São Paulo",
        uf = "SP",
        cep = "04000-000",
        quartos = 2,
        banheiros = 1,
        vagas = 1,
        finalidade = "locacao",
        valorAluguel = 2500,
        valorCondominio,
        valorIptu = 0,
        taxaAdministracaoPercentual = 10,
    };

    private static object Contrato(
        string dataFim = "2027-12-31",
        object? garantia = null,
        decimal valorCondominio = 0)
        => new
        {
            imovelId = 2, // Av. Atlântica — disponível no seed
            dataInicio = "2027-01-01",
            dataFim,
            diaVencimento = 10,
            valorAluguel = 4200,
            valorCondominio,
            valorIptu = 350,
            taxaAdministracaoPercentual = 8,
            garantia = garantia ?? "nenhuma",
            indiceReajuste = "igpm",
            multaRescisoriaAluguais = 3,
            partes = new[] { new { pessoaId = 3, papel = "locatario" } },
            clausulaIds = Array.Empty<int>(),
        };

    private async Task<HttpResponseMessage> PostAdminAsync(string url, object body)
    {
        var admin = await _api.ClienteAdminAsync();
        return await admin.PostAsync(url, ApiFixture.Json(body));
    }

    [Fact]
    public async Task Pessoa_NomeAcimaDaColuna_Retorna400()
    {
        var resposta = await PostAdminAsync("/api/pessoas",
            new { nome = new string('A', 151), tipoPessoa = "fisica" });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        Assert.Equal("Dados inválidos.", json.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Pessoa_EnumIndefinido_Retorna400()
    {
        var resposta = await PostAdminAsync("/api/pessoas",
            new { nome = "Pessoa Válida", tipoPessoa = 99 });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Pessoa_EmailInvalidoOuAcimaDaColuna_Retorna400()
    {
        var invalido = await PostAdminAsync("/api/pessoas",
            new { nome = "Pessoa Válida", tipoPessoa = "fisica", email = "sem-arroba" });
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);

        var longo = await PostAdminAsync("/api/pessoas",
            new { nome = "Pessoa Válida", tipoPessoa = "fisica", email = new string('a', 195) + "@x.com" });
        Assert.Equal(HttpStatusCode.BadRequest, longo.StatusCode);
    }

    [Fact]
    public async Task Imovel_ValorNegativoOuEnumIndefinido_Retorna400()
    {
        var negativo = await PostAdminAsync("/api/imoveis", Imovel(valorCondominio: -100));
        Assert.Equal(HttpStatusCode.BadRequest, negativo.StatusCode);

        var enumInvalido = await PostAdminAsync("/api/imoveis", Imovel(tipoImovel: 99));
        Assert.Equal(HttpStatusCode.BadRequest, enumInvalido.StatusCode);
    }

    [Fact]
    public async Task Contrato_EnumIndefinidoValorNegativoOuDiaInvalido_Retorna400()
    {
        var garantia = await PostAdminAsync("/api/contratos", Contrato(garantia: 99));
        Assert.Equal(HttpStatusCode.BadRequest, garantia.StatusCode);

        var negativo = await PostAdminAsync("/api/contratos", Contrato(valorCondominio: -100));
        Assert.Equal(HttpStatusCode.BadRequest, negativo.StatusCode);

        var dia = await PostAdminAsync("/api/contratos", new
        {
            imovelId = 2,
            dataInicio = "2027-01-01",
            dataFim = "2027-12-31",
            diaVencimento = 31,
            valorAluguel = 4200,
            garantia = "nenhuma",
            indiceReajuste = "igpm",
            multaRescisoriaAluguais = 3,
            partes = new[] { new { pessoaId = 3, papel = "locatario" } },
            clausulaIds = Array.Empty<int>(),
        });
        Assert.Equal(HttpStatusCode.BadRequest, dia.StatusCode);
    }

    [Fact]
    public async Task Contrato_PrazoAcimaDoTeto_Retorna400()
    {
        // 9999 would fan out ~95k Mensalidade rows before this guard.
        var resposta = await PostAdminAsync("/api/contratos", Contrato(dataFim: "9999-12-31"));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        Assert.Contains("prazo máximo", json.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Contrato_RenovacaoAcimaDoTeto_Retorna400()
    {
        var resposta = await PostAdminAsync("/api/contratos/1/renovar",
            new { novaDataFim = "9999-12-31" });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        Assert.Contains("prazo máximo", json.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Vistoria_EnumIndefinidoOuComodoAcimaDaColuna_Retorna400()
    {
        var tipo = await PostAdminAsync("/api/contratos/1/vistorias", new
        {
            tipo = 99,
            data = "2026-10-05",
            itens = new[] { new { comodo = "Sala", descricao = "ok" } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, tipo.StatusCode);

        var comodo = await PostAdminAsync("/api/contratos/1/vistorias", new
        {
            tipo = "entrada",
            data = "2026-10-05",
            itens = new[] { new { comodo = new string('C', 81), descricao = "ok" } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, comodo.StatusCode);
    }

    [Fact]
    public async Task Mensalidade_EnumIndefinidoOuObservacaoAcimaDaColuna_Retorna400()
    {
        // Mensalidade 4 do seed está pendente; nenhuma das chamadas inválidas altera o estado.
        var forma = await PostAdminAsync("/api/mensalidades/4/baixar",
            new { valorPago = 100, formaPagamento = 99 });
        Assert.Equal(HttpStatusCode.BadRequest, forma.StatusCode);

        var observacao = await PostAdminAsync("/api/mensalidades/4/baixar",
            new { formaPagamento = "pix", observacao = new string('x', 501) });
        Assert.Equal(HttpStatusCode.BadRequest, observacao.StatusCode);
    }

    [Fact]
    public async Task Cobranca_ViaIndefinida_Retorna400()
    {
        var resposta = await PostAdminAsync("/api/mensalidades/4/cobranca", new { via = 99 });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task LeadPublico_NomeAcimaDaColuna_Retorna400()
    {
        var client = _api.Client();
        var resposta = await client.PostAsync(
            $"/api/publica/v1/leads?token={ApiFixture.PublicToken}",
            ApiFixture.Json(new { nome = new string('L', 151), email = "lead@example.com" }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task LeadManual_OrigemIndefinida_Retorna400()
    {
        var resposta = await PostAdminAsync("/api/leads", new
        {
            nome = "Lead Manual",
            telefone = "11999990000",
            origem = 99,
        });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Documento_TipoIndefinido_Retorna400()
    {
        var admin = await _api.ClienteAdminAsync();
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("99"), "tipo");
        var arquivo = new ByteArrayContent(Encoding.ASCII.GetBytes("%PDF-1.4"));
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(arquivo, "arquivo", "documento.pdf");

        var resposta = await admin.PostAsync("/api/documentos/pessoa/3", form);

        // Form enum binding already rejects undefined numeric values with 400.
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Usuario_NomeAcimaDaColuna_Retorna400()
    {
        var resposta = await PostAdminAsync("/api/usuarios", new
        {
            nome = new string('U', 151),
            email = "novo.usuario@imobiliaria.local",
            senha = "senha-forte-123",
            role = "Corretor",
        });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}
