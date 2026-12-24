using ImobiManager.Api.Notificacoes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace ImobiManager.Api.Tests.Integration;

/// <summary>
/// Issue #33 — NotificacaoService: one delivery per (mensalidade, tipo, dia) even with a
/// repeated dispatch, failed sends stay pending for the next run, and Pessoa.Email accepts
/// only a single bare address.
/// </summary>
public class NotificacaoDedupeTests : IClassFixture<NotificacaoDedupeTests.Fixture>
{
    public class FakeEmailSender : IEmailSender
    {
        public bool Falhar { get; set; }
        public int Tentativas { get; private set; }
        public List<NotificacaoEmail> Enviados { get; } = [];

        public Task EnviarAsync(NotificacaoEmail email, CancellationToken ct = default)
        {
            Tentativas++;
            if (Falhar) throw new InvalidOperationException("smtp indisponível");
            Enviados.Add(email);
            return Task.CompletedTask;
        }
    }

    /// <summary>SMTP "ativo", mas com o transporte substituído por um dublê (nenhuma conexão real).</summary>
    public class Fixture : ApiFixture
    {
        public FakeEmailSender Sender { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("Smtp:Ativo", "true");
            builder.UseSetting("Smtp:Host", "smtp.test.local");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(Sender);
            });
        }
    }

    private readonly Fixture _api;

    public NotificacaoDedupeTests(Fixture api) => _api = api;

    private async Task<int> DispararAsync()
    {
        var admin = await _api.ClienteAdminAsync();
        var resposta = await admin.PostAsync("/api/notificacoes/disparar", content: null);
        resposta.EnsureSuccessStatusCode();
        return (await ApiFixture.LerJsonAsync(resposta)).GetProperty("enviadas").GetInt32();
    }

    [Fact]
    public async Task Disparo_RepetidoNoMesmoDia_NaoReenviaENaoDescartaFalhas()
    {
        var sender = _api.Sender;

        // 1) SMTP fora do ar: nada é entregue nem registrado.
        sender.Falhar = true;
        Assert.Equal(0, await DispararAsync());
        var pendentes = sender.Tentativas;
        Assert.True(pendentes >= 1, "seed tem ao menos 1 mensalidade atrasada com e-mail de locatário");

        // 2) SMTP volta: todas as pendências são entregues (as falhas não foram perdidas).
        sender.Falhar = false;
        Assert.Equal(pendentes, await DispararAsync());
        Assert.Equal(pendentes, sender.Enviados.Count);

        // 3) Disparo repetido no mesmo dia não reenvia nada.
        Assert.Equal(0, await DispararAsync());
        Assert.Equal(pendentes, sender.Enviados.Count);
    }

    [Fact]
    public async Task Pessoa_EmailComListaDeDestinatarios_Retorna400()
    {
        var admin = await _api.ClienteAdminAsync();

        var resposta = await admin.PostAsync("/api/pessoas", ApiFixture.Json(new
        {
            nome = "Pessoa E-mail Inválido",
            tipoPessoa = "fisica",
            papeis = "locatario",
            email = "maria.souza@email.com,terceiro@outra.com",
        }));

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}
