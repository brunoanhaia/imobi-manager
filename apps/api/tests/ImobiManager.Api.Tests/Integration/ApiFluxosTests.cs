using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ImobiManager.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Fluxos de ponta a ponta contra a API real (banco PostgreSQL dedicado por classe,
/// dados do seed determinísticos: pessoas 1–5, imóveis 1–3, contrato CT-2026-0001).
/// Cada teste é autossuficiente — sem dependência de ordem de execução.
/// </summary>
public class ApiFluxosTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;

    public ApiFluxosTests(ApiFixture api)
    {
        _api = api;
    }

    // ------------------------------------------------------------------ auth e RBAC

    [Fact]
    public async Task Login_WithInvalidCredentials_Returns401Generic()
    {
        var resposta = await _api.Client().PostAsync("/api/auth/login",
            ApiFixture.Json(new { email = "admin@imobiliaria.local", senha = "senha-errada" }));

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        Assert.Equal("E-mail ou senha inválidos.", json.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Login_Admin_RetornaTokenComPerfil()
    {
        var client = await _api.ClienteAutenticadoAsync(ApiFixture.EmailAdmin, ApiFixture.SenhaAdmin);

        var eu = await ApiFixture.GetJsonAsync(client, "/api/auth/me");

        Assert.True(eu.GetProperty("id").GetInt32() > 0); // "sub" claim mapped → NameIdentifier
        Assert.Equal("Administrador", eu.GetProperty("nome").GetString());
        Assert.Equal("Admin", eu.GetProperty("role").GetString());
    }

    [Fact]
    public async Task RotaProtegida_SemToken_Retorna401()
    {
        var resposta = await _api.Client().GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Financeiro_TentaCriarContrato_Retorna403()
    {
        // Matriz RBAC (RF-AUT-03): financeiro NÃO cria contrato.
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        var resposta = await financeiro.PostAsync("/api/contratos",
            ApiFixture.Json(new { imovelId = 3 }));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Dashboard_RetornaDadosDoSeed()
    {
        var client = await _api.ClienteAdminAsync();

        var dashboard = await ApiFixture.GetJsonAsync(client, "/api/dashboard");

        Assert.True(dashboard.GetProperty("imoveisLocados").GetInt32() >= 1);
        Assert.True(dashboard.GetProperty("contratosAtivos").GetInt32() >= 1);
    }

    // ------------------------------------------------------------------ bloqueio documental (RF-CONT-02)

    [Fact]
    public async Task Contrato_ComLocatarioSemDocumentos_Retorna400ComPendencias()
    {
        var client = await _api.ClienteAdminAsync();

        // Imóvel próprio para o teste (não disputa com outros fluxos).
        var imovel = await CriarImovelLocavelAsync(client);

        // Pedro (id 4) está sem documentos no seed.
        var resposta = await client.PostAsync("/api/contratos", ApiFixture.Json(new
        {
            imovelId = imovel,
            dataInicio = "2027-01-01",
            dataFim = "2027-12-31",
            diaVencimento = 10,
            valorAluguel = 4200,
            garantia = "caucao",
            valorCaucao = 8400,
            indiceReajuste = "igpm",
            multaRescisoriaAluguais = 3,
            partes = new[] { new { pessoaId = 4, papel = "locatario" } },
            clausulaIds = Array.Empty<int>(),
        }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        var pendencias = json.GetProperty("errors").GetProperty("pendencias");
        var pendencia = pendencias[0];

        Assert.Equal("Pedro Henrique Lima", pendencia.GetProperty("pessoaNome").GetString());
        var tipos = pendencia.GetProperty("tiposPendentes").EnumerateArray().Select(t => t.GetInt32()).ToList();
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, tipos); // RG, CNH, CPF, residência, renda
    }

    [Fact]
    public async Task Contrato_GarantiaFiadorSemFiador_Retorna400()
    {
        var client = await _api.ClienteAdminAsync();

        // Imóvel próprio para o teste; Maria (id 3) tem documentos aprovados,
        // mas sem fiador nas partes → erro de garantia.
        var imovel = await CriarImovelLocavelAsync(client);

        var resposta = await client.PostAsync("/api/contratos", ApiFixture.Json(new
        {
            imovelId = imovel,
            dataInicio = "2027-01-01",
            dataFim = "2027-12-31",
            diaVencimento = 10,
            valorAluguel = 4200,
            garantia = "fiador",
            indiceReajuste = "igpm",
            multaRescisoriaAluguais = 3,
            partes = new[] { new { pessoaId = 3, papel = "locatario" } },
            clausulaIds = Array.Empty<int>(),
        }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        Assert.Contains("fiador", json.GetProperty("title").GetString());
    }

    // ------------------------------------------------------------------ criação completa (RF-CONT-01/03/06)

    [Fact]
    public async Task Contrato_Completo_CriaMensalidadesProporcionaisELocaImovel()
    {
        var client = await _api.ClienteAdminAsync();

        var resposta = await client.PostAsync("/api/contratos", ApiFixture.Json(new
        {
            imovelId = 2, // Av. Atlântica — disponível
            dataInicio = "2026-12-15",
            dataFim = "2027-12-14",
            diaVencimento = 10,
            valorAluguel = 4200,
            valorCondominio = 0,
            valorIptu = 350,
            taxaAdministracaoPercentual = 8,
            garantia = "fiador",
            indiceReajuste = "igpm",
            multaRescisoriaAluguais = 3,
            partes = new[]
            {
                new { pessoaId = 3, papel = "locatario" },
                new { pessoaId = 5, papel = "fiador" },
            },
            clausulaIds = new[] { 1, 2, 3, 4, 5, 6, 7, 8 },
            clausulasExtras = "Permitido 1 animal de pequeno porte.",
        }));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var contrato = await ApiFixture.LerJsonAsync(resposta);
        var contratoId = contrato.GetProperty("id").GetInt32();
        Assert.Equal("CT-2026-0002", contrato.GetProperty("numero").GetString());
        Assert.Equal("ativo", contrato.GetProperty("status").GetString());

        // Mensalidades: 13 competências com prorata die nas pontas.
        var mensalidades = await ApiFixture.GetJsonAsync(client, $"/api/mensalidades?contratoId={contratoId}&tamanho=50");
        var items = mensalidades.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(13, items.Count);
        Assert.Equal(2303.23m, items[0].GetProperty("valorAluguel").GetDecimal()); // 4200 × 17/31
        Assert.Equal("2026-12-15", items[0].GetProperty("vencimento").GetString()); // first charge is due on usage start
        Assert.Equal(1896.77m, items[^1].GetProperty("valorAluguel").GetDecimal()); // 4200 × 14/31
        Assert.Equal(12 * 4200m, items.Sum(m => m.GetProperty("valorAluguel").GetDecimal()));

        // Imóvel passa a Locado e não pode entrar em outro contrato.
        var imovel = await ApiFixture.GetJsonAsync(client, "/api/imoveis/2");
        Assert.Equal("locado", imovel.GetProperty("status").GetString());

        var repetida = await client.PostAsync("/api/contratos", ApiFixture.Json(new
        {
            imovelId = 2,
            dataInicio = "2027-02-01",
            dataFim = "2028-01-31",
            diaVencimento = 10,
            valorAluguel = 4200,
            garantia = "nenhuma",
            indiceReajuste = "igpm",
            multaRescisoriaAluguais = 3,
            partes = new[] { new { pessoaId = 3, papel = "locatario" } },
            clausulaIds = Array.Empty<int>(),
        }));
        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
    }

    // ------------------------------------------------------------------ ciclo de vida do contrato

    [Fact]
    public async Task ContratoDoSeed_PdfEhUmPdfValido()
    {
        var client = await _api.ClienteAdminAsync();

        var resposta = await client.GetAsync("/api/contratos/1/pdf");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("application/pdf", resposta.Content.Headers.ContentType?.MediaType);
        var bytes = await resposta.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 10_000, $"PDF pequeno demais: {bytes.Length} bytes");
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public async Task EncerrarContratoDoSeed_CalculaMultaCancelaFuturasELiberaImovel()
    {
        var client = await _api.ClienteAdminAsync();

        var resposta = await client.PostAsync("/api/contratos/1/encerrar",
            ApiFixture.Json(new { dataEfetiva = "2026-12-03", motivo = "Rescisão amigável (teste de integração)" }));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var resultado = await ApiFixture.LerJsonAsync(resposta);
        Assert.Equal("rescindido", resultado.GetProperty("status").GetString());
        Assert.Equal(6284.34m, resultado.GetProperty("multaCobrada").GetDecimal()); // 305/364 × 7500 (Lei 8.245/91)
        Assert.True(resultado.GetProperty("mensalidadesCanceladas").GetInt32() >= 10);

        var imovel = await ApiFixture.GetJsonAsync(client, "/api/imoveis/1");
        Assert.Equal("disponivel", imovel.GetProperty("status").GetString());
    }

    // ------------------------------------------------------------------ financeiro

    [Fact]
    public async Task FluxoFinanceiro_EstornoBaixaEBaixaDuplicadaERecibo()
    {
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        // Mensalidade 1 do seed está paga (competência de 2 meses atrás).
        var estorno = await financeiro.PostAsync("/api/mensalidades/1/estornar", content: null);
        Assert.Equal(HttpStatusCode.OK, estorno.StatusCode);
        var estornada = await ApiFixture.LerJsonAsync(estorno);
        Assert.Equal("atrasado", estornada.GetProperty("status").GetString()); // vencimento já passou

        // Financeiro PODE baixar (matriz RF-AUT-03).
        var baixa = await financeiro.PostAsync("/api/mensalidades/1/baixar",
            ApiFixture.Json(new { formaPagamento = "pix" }));
        Assert.Equal(HttpStatusCode.OK, baixa.StatusCode);
        var baixada = await ApiFixture.LerJsonAsync(baixa);
        Assert.Equal("pago", baixada.GetProperty("status").GetString());

        // Baixa duplicada é rejeitada.
        var repetida = await financeiro.PostAsync("/api/mensalidades/1/baixar",
            ApiFixture.Json(new { formaPagamento = "pix" }));
        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);

        // Recibo disponível após o pagamento.
        var recibo = await financeiro.GetAsync("/api/mensalidades/1/recibo");
        Assert.Equal(HttpStatusCode.OK, recibo.StatusCode);
        var bytes = await recibo.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    // ------------------------------------------------------------------ documentos

    [Fact]
    public async Task FluxoDocumento_UploadAnaliseEAtualizacaoDoChecklist()
    {
        var admin = await _api.ClienteAdminAsync();

        // Upload de "RG" para Pedro (pessoa 4, sem documentos no seed).
        using var form = new MultipartFormDataContent();
        var pdf = new ByteArrayContent(System.Text.Encoding.ASCII.GetBytes("%PDF-1.4 teste de integração"));
        pdf.Headers.ContentType = MediaTypeHeaderValue.Parse("application/pdf");
        form.Add(pdf, "arquivo", "rg-teste.pdf");
        form.Add(new StringContent("rg"), "tipo");

        var upload = await admin.PostAsync("/api/documentos/pessoa/4", form);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var documento = await ApiFixture.LerJsonAsync(upload);
        Assert.Equal("emAnalise", documento.GetProperty("status").GetString());

        // Aprovar.
        var analise = await admin.PutAsync($"/api/documentos/{documento.GetProperty("id").GetInt32()}/analisar",
            ApiFixture.Json(new { status = "aprovado", observacao = "Legível (teste)." }));
        Assert.Equal(HttpStatusCode.OK, analise.StatusCode);

        // Checklist: grupo identidade satisfeito — RG e CNH deixam de ser pendência.
        var checklist = await ApiFixture.GetJsonAsync(admin, "/api/pessoas/4/checklist");
        var itens = checklist.GetProperty("itens").EnumerateArray().ToList();
        var rg = itens.Single(i => i.GetProperty("tipo").GetString() == "rg");
        var cnh = itens.Single(i => i.GetProperty("tipo").GetString() == "cnh");
        Assert.False(rg.GetProperty("pendente").GetBoolean());
        Assert.False(cnh.GetProperty("pendente").GetBoolean());
        Assert.True(itens.Single(i => i.GetProperty("tipo").GetString() == "cpf").GetProperty("pendente").GetBoolean());

        // Download audita e entrega o arquivo.
        var download = await admin.GetAsync($"/api/documentos/{documento.GetProperty("id").GetInt32()}/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);

        // Audit records the real authenticated user id (not 0).
        var adminId = (await ApiFixture.GetJsonAsync(admin, "/api/auth/me")).GetProperty("id").GetInt32();
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var documentId = documento.GetProperty("id").GetInt32();
        var storedDocument = await db.Documentos.AsNoTracking().SingleAsync(d => d.Id == documentId);
        Assert.Equal(adminId, storedDocument.AnalisadoPorId);
        var access = await db.DocumentoAcessos.AsNoTracking().SingleAsync(a => a.DocumentoId == documentId);
        Assert.Equal(adminId, access.UsuarioId);
    }

    [Fact]
    public async Task Upload_ExtensaoInvalida_Retorna400()
    {
        var admin = await _api.ClienteAdminAsync();

        using var form = new MultipartFormDataContent();
        var txt = new ByteArrayContent(System.Text.Encoding.ASCII.GetBytes("conteudo"));
        txt.Headers.ContentType = MediaTypeHeaderValue.Parse("text/plain");
        form.Add(txt, "arquivo", "documento.txt");
        form.Add(new StringContent("cpf"), "tipo");

        var resposta = await admin.PostAsync("/api/documentos/pessoa/4", form);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Upload_SpoofedImageContent_Returns400()
    {
        var admin = await _api.ClienteAdminAsync();

        // Extensão e Content-Type de imagem, conteúdo HTML: rejeitado pelos magic bytes.
        using var form = new MultipartFormDataContent();
        var html = new ByteArrayContent(System.Text.Encoding.ASCII.GetBytes("<html><script>alert(1)</script></html>"));
        html.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
        form.Add(html, "arquivo", "rg.png");
        form.Add(new StringContent("rg"), "tipo");

        var resposta = await admin.PostAsync("/api/documentos/pessoa/4", form);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task ImovelFoto_ValidPngWithForgedHeaders_UsesDerivedTypeAndDeterministicName()
    {
        var admin = await _api.ClienteAdminAsync();
        var imovelId = await CriarImovelLocavelAsync(admin);

        using var form = new MultipartFormDataContent();
        var png = new ByteArrayContent(ApiFixture.PngBytes());
        png.Headers.ContentType = MediaTypeHeaderValue.Parse("text/html");
        form.Add(png, "arquivos", "casa.jpeg");

        var upload = await admin.PostAsync($"/api/imoveis/{imovelId}/fotos", form);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var fotos = await ApiFixture.LerJsonAsync(upload);
        var fotoId = fotos[0].GetProperty("id").GetInt32();

        var arquivo = await admin.GetAsync($"/api/imoveis/fotos/{fotoId}/arquivo");
        Assert.Equal(HttpStatusCode.OK, arquivo.StatusCode);
        Assert.Equal("image/png", arquivo.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", arquivo.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains($"foto-{fotoId}.png", arquivo.Content.Headers.ContentDisposition?.ToString());
    }

    // ------------------------------------------------------------------ cláusulas (acesso de leitura a todos)

    [Fact]
    public async Task Corretor_PodeListarBibliotecaDeClausulas()
    {
        var corretora = await _api.ClienteAutenticadoAsync(ApiFixture.EmailCorretora, ApiFixture.SenhaCorretora);

        var clausulas = await ApiFixture.GetJsonAsync(corretora, "/api/clausulas?somenteAtivas=true");

        Assert.Equal(8, clausulas.GetArrayLength());
    }

    // ------------------------------------------------------------------ apoio

    /// <summary>Cria um imóvel locacionável próprio (evita disputa entre testes).</summary>
    private static async Task<int> CriarImovelLocavelAsync(HttpClient client)
    {
        var resposta = await client.PostAsync("/api/imoveis", ApiFixture.Json(new
        {
            tipoImovel = "apartamento",
            proprietarioId = 1,
            logradouro = "Rua Autônoma dos Testes",
            numero = $"{Guid.NewGuid().ToString("N")[..6]}",
            bairro = "Vila Teste",
            cidade = "São Paulo",
            uf = "SP",
            cep = "04000-000",
            quartos = 2,
            banheiros = 1,
            vagas = 1,
            finalidade = "locacao",
            valorAluguel = 2500,
            valorVenda = 0,
            valorCondominio = 0,
            valorIptu = 0,
            taxaAdministracaoPercentual = 10,
            descricao = "Imóvel de teste autossuficiente.",
        }));
        resposta.EnsureSuccessStatusCode();
        var imovel = await ApiFixture.LerJsonAsync(resposta);
        return imovel.GetProperty("id").GetInt32();
    }
}
