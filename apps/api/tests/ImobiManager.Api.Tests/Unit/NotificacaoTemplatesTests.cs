using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Notificacoes;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>B4 — conteúdo dos e-mails de vencimento e atraso.</summary>
public class NotificacaoTemplatesTests
{
    private static readonly DateOnly Vencimento = new(2026, 12, 10);

    [Fact]
    public void TemplateVencimento_MencionaDataValorEImovel()
    {
        var email = NotificacaoService.TemplateVencimento(
            "maria.souza@email.com", "Maria Aparecida Souza", "Rua das Acácias, 123", Vencimento, 3070m);

        Assert.Equal("maria.souza@email.com", email.Destinatario);
        Assert.Contains("10/12/2026", email.Assunto);
        Assert.Contains("Maria Aparecida Souza", email.Corpo);
        Assert.Contains("Rua das Acácias, 123", email.Corpo);
        Assert.Contains(Formato.Brl(3070m), email.Corpo);
        Assert.DoesNotContain("atraso", email.Corpo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TemplateAtraso_CalculaMoraENaoAlteraValorOriginal()
    {
        var hoje = new DateOnly(2026, 12, 3); // 23 dias após 10/11

        var email = NotificacaoService.TemplateAtraso(
            "maria.souza@email.com", "Maria Aparecida Souza", "Rua das Acácias, 123",
            Vencimento.AddDays(-30), 3070m, hoje);

        Assert.Contains("em atraso", email.Assunto, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("23 dia(s)", email.Corpo);
        Assert.Contains(Formato.Brl(3070m), email.Corpo); // valor original preservado
        Assert.Contains(Formato.Brl(307m), email.Corpo); // multa 10%
        Assert.Contains(Formato.Brl(23.54m), email.Corpo); // juros 3070 × 1% × 23/30
        // total devido = 3070 + 330,54
        Assert.Contains(Formato.Brl(3400.54m), email.Corpo);
    }
}
