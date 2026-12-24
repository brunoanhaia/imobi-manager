using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;
using Microsoft.Extensions.Options;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ImobiManager.Api.Pdf;

/// <summary>RF-FIN-03: recibo de pagamento em PDF.</summary>
public class ReciboPdfGenerator(IOptions<EmpresaOptions> options)
{
    static ReciboPdfGenerator() => PdfSetup.Inicializar();

    public byte[] Gerar(Mensalidade m)
    {
        var empresa = options.Value;
        var c = m.Contrato!;
        var imovel = c.Imovel!;
        var locatario = c.Partes.FirstOrDefault(p => p.Papel == PartePapel.Locatario)?.Pessoa?.Nome ?? "—";
        var competencia = $"{Formato.NomeMes(m.Competencia.Month)}/{m.Competencia.Year:0000}";
        var numeroRecibo = $"REC-{c.Numero}-{m.Sequencia:00}";
        var composicao = CalculadoraFinanceira.Calcular(
            m.ValorAluguel, m.ValorCondominio, m.ValorIptu, m.ValorPago, c.TaxaAdministracaoPercentual);
        var desconto = m.ValorTotal - composicao.TotalRecebido;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.6f, Unit.Centimetre);
                page.DefaultTextStyle(t => t.FontSize(10f));

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().AlignCenter().Text(empresa.Nome.ToUpperInvariant()).Bold().FontSize(13);
                    col.Item().AlignCenter()
                        .Text($"CNPJ {empresa.Cnpj} — CRECI {empresa.Crecci} — {empresa.Telefone}")
                        .FontSize(8).FontColor(Colors.Grey.Darken1);
                    col.Item().PaddingTop(6).AlignCenter().Text("RECIBO DE PAGAMENTO").Bold().FontSize(14);
                    col.Item().AlignCenter().Text($"Nº {numeroRecibo}").FontSize(9).FontColor(Colors.Grey.Darken2);
                    col.Item().PaddingTop(4).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);

                    col.Item().PaddingTop(4).Text(
                        $"Recebemos de {locatario}, locatário(a) do imóvel sito em " +
                        $"{imovel.Logradouro}, {imovel.Numero}, {imovel.Bairro}, {imovel.Cidade}/{imovel.Uf}, " +
                        $"contratado sob o nº {c.Numero}, a quantia abaixo discriminada, referente à competência " +
                        $"de {competencia}, dando plena e geral quitação.");

                    col.Item().PaddingTop(6).Table(tab =>
                    {
                        tab.ColumnsDefinition(cd =>
                        {
                            cd.ConstantColumn(60);
                            cd.ConstantColumn(260);
                            cd.RelativeColumn();
                        });

                        IContainer Celula(IContainer cell) => cell.Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(5);
                        IContainer CelulaCabecalho(IContainer cell) => Celula(cell).Background(Colors.Grey.Lighten3);

                        tab.Header(h =>
                        {
                            h.Cell().Element(CelulaCabecalho).Text("Seq.");
                            h.Cell().Element(CelulaCabecalho).Text("Descrição");
                            h.Cell().Element(CelulaCabecalho).AlignRight().Text("Valor");
                        });

                        tab.Cell().Element(Celula).Text($"{m.Sequencia:00}");
                        tab.Cell().Element(Celula).Text($"Aluguel — {competencia}");
                        tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(composicao.Aluguel));

                        if (composicao.Condominio > 0)
                        {
                            tab.Cell().Element(Celula).Text(string.Empty);
                            tab.Cell().Element(Celula).Text("Taxa de condomínio");
                            tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(composicao.Condominio));
                        }

                        if (composicao.Iptu > 0)
                        {
                            tab.Cell().Element(Celula).Text(string.Empty);
                            tab.Cell().Element(Celula).Text("IPTU");
                            tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(composicao.Iptu));
                        }

                        if (composicao.Acrescimos > 0)
                        {
                            tab.Cell().Element(Celula).Text(string.Empty);
                            tab.Cell().Element(Celula).Text("Mora e juros");
                            tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(composicao.Acrescimos));
                        }

                        tab.Cell().Element(Celula).Text(string.Empty);
                        tab.Cell().Element(Celula).Text("TOTAL RECEBIDO").Bold();
                        tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(composicao.TotalRecebido)).Bold();
                    });

                    if (desconto > 0)
                    {
                        col.Item().PaddingTop(6).Text(
                            $"Diferença entre o valor devido e o recebido: {Formato.Brl(desconto)}.")
                            .FontSize(9).FontColor(Colors.Grey.Darken2);
                    }

                    col.Item().PaddingTop(8).Text(
                        $"Forma de pagamento: {NomeForma(m.FormaPagamento)}. " +
                        $"Data do pagamento: {m.DataPagamento?.ToString("dd/MM/yyyy") ?? "—"}. " +
                        $"Vencimento: {m.Vencimento:dd/MM/yyyy}.")
                        .FontSize(9).FontColor(Colors.Grey.Darken2);

                    var detalheRepasse = composicao.Acrescimos != 0
                        ? $"rendimento tributável de {Formato.Brl(composicao.RendimentoTributavel)} + mora/juros de {Formato.Brl(composicao.Acrescimos)}"
                        : $"rendimento tributável de {Formato.Brl(composicao.RendimentoTributavel)} (aluguel menos taxa de administração de {c.TaxaAdministracaoPercentual:N2}%)";
                    col.Item().PaddingTop(10).Text(
                        $"Repasse líquido ao proprietário ({imovel.Proprietario!.Nome}): " +
                        $"{Formato.Brl(composicao.RepasseLiquido)} ({detalheRepasse}); " +
                        $"condomínio e IPTU são encargos de terceiros repassados sem retenção.")
                        .FontSize(9).FontColor(Colors.Grey.Darken2);

                    col.Item().PaddingTop(28).AlignCenter().Text("_____________________________");
                    col.Item().AlignCenter().Text(empresa.Nome).FontSize(9).FontColor(Colors.Grey.Darken2);
                });
            });
        }).GeneratePdf();
    }

    private static string NomeForma(FormaPagamento? forma) => forma switch
    {
        FormaPagamento.Dinheiro => "dinheiro",
        FormaPagamento.Pix => "PIX",
        FormaPagamento.Transferencia => "transferência bancária",
        FormaPagamento.Deposito => "depósito bancário",
        FormaPagamento.Boleto => "boleto",
        _ => "não informada"
    };
}
