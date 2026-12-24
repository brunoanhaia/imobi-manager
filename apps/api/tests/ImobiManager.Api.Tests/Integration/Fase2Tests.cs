using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Fase 2 — API pública v1 (RF-APIPUB-01), feeds VRSync (RF-PORT-01) e leads (RF-LEAD-01).
/// Seed determinístico: IM-00002 publica em Zap/VivaReal e no site; IM-00003 só no OLX.
/// </summary>
public class Fase2Tests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _api;
    private static readonly string FeedsToken = ApiFixture.PublicFeedsToken;
    private const string Pub = "/api/publica/v1";

    public Fase2Tests(ApiFixture api) => _api = api;

    // ------------------------------------------------------------------ API pública (token)

    [Fact]
    public async Task ApiPublica_SemToken_Retorna401()
    {
        var resposta = await _api.Client().GetAsync($"{Pub}/imoveis");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task ApiPublica_TokenDoSiteEmQueryString_Retorna401()
    {
        // O token do site só é aceito no header X-Api-Token — nunca em URL (logs/Referer).
        var resposta = await _api.Client().GetAsync($"{Pub}/imoveis?token={ApiFixture.PublicToken}");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task ApiPublica_TokenDoSite_NaoAcessaFeeds()
    {
        var resposta = await _api.ClienteSite().GetAsync($"{Pub}/feeds/zap");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task ApiPublica_TokenDosFeeds_NaoAcessaSiteNemLeads()
    {
        var feeds = _api.ClienteFeeds();

        var imoveis = await feeds.GetAsync($"{Pub}/imoveis");
        var leads = await feeds.PostAsync($"{Pub}/leads", ApiFixture.Json(new { nome = "Portais", email = "portais@email.com" }));

        Assert.Equal(HttpStatusCode.Unauthorized, imoveis.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, leads.StatusCode);
    }

    [Fact]
    public async Task ApiPublica_Foto_AceitaTokenDoSiteNoHeaderEDosFeedsNaQuery()
    {
        var semToken = await _api.Client().GetAsync($"{Pub}/fotos/1");
        var siteEmQuery = await _api.Client().GetAsync($"{Pub}/fotos/1?token={ApiFixture.PublicToken}");
        var siteNoHeader = await _api.ClienteSite().GetAsync($"{Pub}/fotos/1");
        var feedsNaQuery = await _api.Client().GetAsync($"{Pub}/fotos/1?token={FeedsToken}");

        Assert.Equal(HttpStatusCode.Unauthorized, semToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, siteEmQuery.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, siteNoHeader.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, feedsNaQuery.StatusCode);
    }

    [Fact]
    public async Task ApiPublica_ComToken_ListaSomenteImoveisPublicadosNoSite()
    {
        var json = await ApiFixture.GetJsonAsync(_api.ClienteSite(), $"{Pub}/imoveis?tamanho=50");

        var codigos = json.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("codigo").GetString()).ToList();

        Assert.Contains("IM-00002", codigos);  // publicado no site
        Assert.DoesNotContain("IM-00001", codigos); // locado — nunca sai no site
        Assert.DoesNotContain("IM-00003", codigos); // publicado apenas no OLX

        // Nada de dados internos no contrato público.
        var imovel2 = json.GetProperty("items")[0];
        Assert.False(imovel2.TryGetProperty("proprietario", out _));
        Assert.False(imovel2.TryGetProperty("taxaAdministracaoPercentual", out _));
    }

    [Fact]
    public async Task ApiPublica_FichaDoImovel_PublicadaEDetalhada()
    {
        var json = await ApiFixture.GetJsonAsync(_api.ClienteSite(), $"{Pub}/imoveis/2");

        Assert.Equal("Casa ampla nos Jardins com quintal e churrasqueira", json.GetProperty("titulo").GetString());
        Assert.Equal("casa", json.GetProperty("tipo").GetString());
        Assert.True(json.GetProperty("valorAluguel").GetDecimal() > 0);
    }

    [Fact]
    public async Task ApiPublica_FichaDeImovelNaoPublicado_Retorna404()
    {
        var resposta = await _api.ClienteSite().GetAsync($"{Pub}/imoveis/1");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    // ------------------------------------------------------------------ feeds (RF-PORT-01)

    [Fact]
    public async Task FeedZap_EstruturaVrsyncComImovelPublicado()
    {
        var resposta = await _api.Client().GetAsync($"{Pub}/feeds/zap?token={FeedsToken}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("application/xml", resposta.Content.Headers.ContentType?.MediaType);
        var xml = await resposta.Content.ReadAsStringAsync();

        Assert.Contains("<Listings>", xml);
        Assert.Contains("<ListingID>IM-00002</ListingID>", xml);
        Assert.Contains("<TransactionType>Rent|Sale</TransactionType>", xml); // Ambas no seed
        Assert.Contains("<RentalPrice>4200.00</RentalPrice>", xml);
        Assert.Contains("<SalePrice>2150000.00</SalePrice>", xml);
        Assert.Contains("<Neighborhood>Jardins</Neighborhood>", xml);
        Assert.DoesNotContain("IM-00003", xml); // OLX apenas
        Assert.DoesNotContain("IM-00001", xml); // locado não é anunciado
    }

    [Fact]
    public async Task FeedOlx_ContemSomenteOsImoveisMarcadosParaOlx()
    {
        var xml = await _api.ClienteFeeds().GetStringAsync($"{Pub}/feeds/olx");

        Assert.Contains("<ListingID>IM-00003</ListingID>", xml); // sala comercial: flag OLX
        Assert.DoesNotContain("IM-00002", xml);                 // casa está no feed Zap/VivaReal, não no OLX
    }

    [Fact]
    public async Task FeedPortalInexistente_Retorna400()
    {
        var resposta = await _api.ClienteFeeds().GetAsync($"{Pub}/feeds/chaves");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    // ------------------------------------------------------------------ leads (RF-LEAD-01)

    [Fact]
    public async Task LeadDoSite_OrigemRastreavelEPipelineCompleto()
    {
        // 1. Site cria o lead via API pública.
        var leadResposta = await _api.ClienteSite().PostAsync($"{Pub}/leads", ApiFixture.Json(new
        {
            nome = "Rita de Cássia Moraes",
            email = "rita.moraes@email.com",
            telefone = "(11) 91234-5678",
            mensagem = "Tenho interesse em visitar a casa dos Jardins neste fim de semana.",
            imovelId = 2,
        }));
        Assert.Equal(HttpStatusCode.Created, leadResposta.StatusCode);
        Assert.Null(leadResposta.Headers.Location); // rota POST-only: sem Location
        var lead = await ApiFixture.LerJsonAsync(leadResposta);
        var leadId = lead.GetProperty("id").GetInt32();
        Assert.True(leadId > 0);
        Assert.True(lead.TryGetProperty("recebidoEm", out _));
        // Resposta pública mínima: nada de endereço do imóvel nem dados internos do lead.
        Assert.False(lead.TryGetProperty("imovelEndereco", out _));
        Assert.False(lead.TryGetProperty("nome", out _));
        Assert.False(lead.TryGetProperty("email", out _));
        Assert.False(lead.TryGetProperty("interacoes", out _));
        Assert.False(lead.TryGetProperty("origem", out _));

        // 2. A equipe enxerga o lead com origem e imóvel de interesse.
        var admin = await _api.ClienteAdminAsync();
        var listagem = await ApiFixture.GetJsonAsync(admin, "/api/leads?origem=site");
        Assert.Equal(1, listagem.GetProperty("total").GetInt32());
        Assert.Equal("IM-00002", listagem.GetProperty("items")[0].GetProperty("imovelCodigo").GetString());

        // 3. Dashboard conta o lead novo.
        var dashboard = await ApiFixture.GetJsonAsync(admin, "/api/dashboard");
        Assert.Equal(1, dashboard.GetProperty("leadsNovos").GetInt32());

        // 4. Atribui corretora e muda status — histórico registra a mudança.
        var atualizacao = await admin.PutAsync($"/api/leads/{leadId}",
            ApiFixture.Json(new { status = "emAtendimento", corretorResponsavelId = 2 }));
        Assert.Equal(HttpStatusCode.OK, atualizacao.StatusCode);

        var detalhe = await ApiFixture.GetJsonAsync(admin, $"/api/leads/{leadId}");
        Assert.Equal("emAtendimento", detalhe.GetProperty("status").GetString());
        Assert.Equal("Ana Corretora", detalhe.GetProperty("corretorNome").GetString());
        Assert.True(detalhe.GetProperty("interacoes").GetArrayLength() >= 2);

        // 5. Interação de atendimento move/conspira o pipeline.
        var interacao = await admin.PostAsync($"/api/leads/{leadId}/interacoes",
            ApiFixture.Json(new { texto = "Cliente confirmou visita para sábado às 10h." }));
        Assert.Equal(HttpStatusCode.OK, interacao.StatusCode);

        // 6. Dashboard zerou os novos.
        dashboard = await ApiFixture.GetJsonAsync(admin, "/api/dashboard");
        Assert.Equal(0, dashboard.GetProperty("leadsNovos").GetInt32());
    }

    [Fact]
    public async Task LeadPublico_ParaImovelNaoPublicado_Retorna400()
    {
        // IM-00001 está locado (não publicado): o site não deve aceitar contato.
        var resposta = await _api.ClienteSite().PostAsync($"{Pub}/leads", ApiFixture.Json(new
        {
            nome = "Curioso",
            email = "curioso@email.com",
            imovelId = 1,
        }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task LeadManual_DaEquipe_ComOrigemDoPortal()
    {
        var admin = await _api.ClienteAdminAsync();

        var resposta = await admin.PostAsync("/api/leads", ApiFixture.Json(new
        {
            nome = "Contato do Zap",
            telefone = "(11) 99876-5432",
            mensagem = "Recebido pelo chat do portal.",
            imovelId = 2,
            origem = "zap",
        }));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var lead = await ApiFixture.LerJsonAsync(resposta);
        Assert.Equal("zap", lead.GetProperty("origem").GetString());
    }

    [Fact]
    public async Task LeadSemContato_Retorna400()
    {
        var resposta = await _api.ClienteSite().PostAsync($"{Pub}/leads", ApiFixture.Json(new
        {
            nome = "Sem Contato",
            mensagem = "não deixei nem e-mail nem telefone",
        }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Financeiro_NaoPodeGerenciarLeads()
    {
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        var resposta = await financeiro.GetAsync("/api/leads");

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    // ------------------------------------------------------------------ B3: prestação de contas

    [Fact]
    public async Task PrestacaoDeContas_GeraPdfComDadosDoMes()
    {
        // Financeiro pode gerar (matriz RBAC); João (id 1) é proprietário do imóvel 1.
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);
        var competencia = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-2);
        var primeiroDia = new DateOnly(competencia.Year, competencia.Month, 1);

        var resposta = await financeiro.GetAsync(
            $"/api/prestacao?competencia={primeiroDia:yyyy-MM-dd}&proprietarioId=1");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("application/pdf", resposta.Content.Headers.ContentType?.MediaType);
        var bytes = await resposta.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 5_000, $"PDF pequeno demais: {bytes.Length}");
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public async Task PrestacaoDeContas_CompetenciaInvalida_Retorna400()
    {
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        var resposta = await financeiro.GetAsync(
            $"/api/prestacao?competencia={DateOnly.FromDateTime(DateTime.UtcNow):yyyy-MM-dd}&proprietarioId=1");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task PrestacaoDeContas_CorretorNaoPode_Retorna403()
    {
        var corretora = await _api.ClienteAutenticadoAsync(ApiFixture.EmailCorretora, ApiFixture.SenhaCorretora);
        var competencia = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-2);
        var primeiroDia = new DateOnly(competencia.Year, competencia.Month, 1);

        var resposta = await corretora.GetAsync(
            $"/api/prestacao?competencia={primeiroDia:yyyy-MM-dd}&proprietarioId=1");

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    // ------------------------------------------------------------------ B6: mora nas mensalidades

    [Fact]
    public async Task MensalidadeAtrasada_ExibeDiasDeAtrasoEEncargos()
    {
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        // A 2ª mensalidade do seed (competência do mês passado) está Atrasada.
        var json = await ApiFixture.GetJsonAsync(financeiro, "/api/mensalidades?status=atrasado&tamanho=10");

        var items = json.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(items);

        foreach (var m in items)
        {
            Assert.True(m.GetProperty("diasAtraso").GetInt32() > 0);
            Assert.True(m.GetProperty("multaMora").GetDecimal() > 0);
            Assert.True(m.GetProperty("jurosMora").GetDecimal() > 0);
        }
    }

    [Fact]
    public async Task MensalidadePaga_NaoPossuiMora()
    {
        var financeiro = await _api.ClienteAutenticadoAsync(ApiFixture.EmailFinanceiro, ApiFixture.SenhaFinanceiro);

        var json = await ApiFixture.GetJsonAsync(financeiro, "/api/mensalidades?status=pago&tamanho=5");

        foreach (var m in json.GetProperty("items").EnumerateArray())
        {
            Assert.True(m.TryGetProperty("diasAtraso", out var d) && d.ValueKind == JsonValueKind.Null);
            Assert.True(m.TryGetProperty("multaMora", out var multa) && multa.ValueKind == JsonValueKind.Null);
        }
    }

    // ------------------------------------------------------------------ B4: notificações

    [Fact]
    public async Task Notificacoes_DisparoManual_RetornaContadores()
    {
        // Admin dispara manualmente: conta vencimentos (3 dias) e atrasadas.
        var admin = await _api.ClienteAdminAsync();

        var resposta = await admin.PostAsync("/api/notificacoes/disparar", content: null);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var json = await ApiFixture.LerJsonAsync(resposta);
        Assert.True(json.GetProperty("vencendo").GetInt32() >= 0);
        Assert.True(json.GetProperty("atrasadas").GetInt32() >= 1, "seed tem 1 mensalidade atrasada");
        // SMTP inativo nos testes → e-mails simulados (logados), enviadas = 0.
        Assert.Equal(0, json.GetProperty("enviadas").GetInt32());
    }

    [Fact]
    public async Task Notificacoes_CorretorNaoPode_Retorna403()
    {
        var corretora = await _api.ClienteAutenticadoAsync(ApiFixture.EmailCorretora, ApiFixture.SenhaCorretora);

        var resposta = await corretora.PostAsync("/api/notificacoes/disparar", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    // ------------------------------------------------------------------ B7: índices

    [Fact]
    public async Task IndiceIpca_OuDadosOuDegradacaoComInstrucao()
    {
        var admin = await _api.ClienteAdminAsync();

        var resposta = await admin.GetAsync("/api/indices/ipca");

        // Sem rede: 503 com instrução manual. Com rede: 200 com percentual.
        Assert.True(
            resposta.StatusCode is HttpStatusCode.OK or HttpStatusCode.ServiceUnavailable,
            $"status inesperado: {resposta.StatusCode}");
    }

    [Fact]
    public async Task IndiceIgpm_SemConsultaAutomatica_Retorna501()
    {
        var admin = await _api.ClienteAdminAsync();

        var resposta = await admin.GetAsync("/api/indices/igpm");

        Assert.Equal(HttpStatusCode.NotImplemented, resposta.StatusCode);
    }
}
