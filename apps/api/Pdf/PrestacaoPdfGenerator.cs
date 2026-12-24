using ImobiManager.Api.Common;
using ImobiManager.Api.Services;
using Microsoft.Extensions.Options;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ImobiManager.Api.Pdf;

/// <summary>B3 — Prestação de contas mensal ao proprietário em PDF.</summary>
public class PrestacaoPdfGenerator(IOptions<EmpresaOptions> options)
{
    static PrestacaoPdfGenerator() => PdfSetup.Inicializar();

    public byte[] Gerar(PrestacaoModel model)
    {
        var empresa = options.Value;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.6f, Unit.Centimetre);
                page.DefaultTextStyle(t => t.FontSize(9.5f).LineHeight(1.35f));

                page.Header().Column(col =>
                {
                    col.Item().AlignCenter().Text(empresa.Nome.ToUpperInvariant()).Bold().FontSize(12);
                    col.Item().AlignCenter()
                        .Text($"CNPJ {empresa.Cnpj} — CRECI {empresa.Crecci} — {empresa.Telefone}")
                        .FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                    col.Item().PaddingTop(2).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().AlignCenter().Text("PRESTAÇÃO DE CONTAS — LOCAÇÃO").Bold().FontSize(13);
                    col.Item().AlignCenter()
                        .Text($"Referência: {model.Periodo}   ·   Proprietário: {model.ProprietarioNome}")
                        .FontSize(9.5f).FontColor(Colors.Grey.Darken2);

                    foreach (var imovel in model.Imoveis)
                    {
                        col.Item().Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(8).Column(secao =>
                        {
                            secao.Item().Text(
                                $"{imovel.Codigo} — {imovel.Endereco}   (contrato {imovel.ContratoNumero}, taxa adm. {imovel.TaxaPercentual:N2}%)")
                                .Bold().FontSize(9.5f);

                            if (imovel.Recebidas.Count > 0)
                            {
                                secao.Item().PaddingTop(6).Text("Recebido na competência").Bold().FontSize(8.5f);
                                RenderTabela(secao.Item().PaddingTop(4), imovel.Recebidas);
                            }
                            else
                            {
                                secao.Item().PaddingTop(6).Text("Nenhum recebimento nesta competência.")
                                    .FontColor(Colors.Grey.Darken1).FontSize(8.5f);
                            }

                            if (imovel.Pendentes.Count > 0)
                            {
                                secao.Item().PaddingTop(8).Text("Pendências (com encargos moratórios quando atrasadas)")
                                    .Bold().FontSize(8.5f);
                                RenderTabela(secao.Item().PaddingTop(4), imovel.Pendentes);
                            }
                        });
                    }

                    col.Item().PaddingTop(4).Background(Colors.Grey.Lighten3).Padding(10).Column(resumo =>
                    {
                        resumo.Item().Text("RESUMO DA COMPETÊNCIA").Bold();
                        Linha(resumo, "Aluguéis recebidos", model.AluguelRecebido);
                        Linha(resumo, "(−) Taxa de administração", -model.TaxaAdministracao);
                        Linha(resumo, "= Rendimento tributável (aluguel − taxa)", model.RendimentoTributavel);
                        Linha(resumo, "Encargos de terceiros — condomínio", model.CondominioRecebido);
                        Linha(resumo, "Encargos de terceiros — IPTU", model.IPTURecebido);
                        if (model.AcrescimosRecebidos != 0)
                            Linha(resumo, "Acréscimos recebidos (mora e juros)", model.AcrescimosRecebidos);
                        resumo.Item().PaddingTop(6).BorderTop(0.5f).BorderColor(Colors.Grey.Darken1).PaddingTop(6)
                            .Text($"REPASSE LÍQUIDO AO PROPRIETÁRIO: {Formato.Brl(model.RepasseLiquido)}")
                            .Bold().FontSize(11);
                        resumo.Item().PaddingTop(2).Text(
                            $"TOTAL TRANSFERIDO (inclui encargos de terceiros): {Formato.Brl(model.TotalRepassado)}")
                            .Bold().FontSize(9);
                        resumo.Item().PaddingTop(3).Text(
                            $"Rendimento tributável: {Formato.Brl(model.RendimentoTributavel)}. " +
                            $"Encargos de terceiros: {Formato.Brl(model.EncargosTerceiros)} (não constituem rendimento).")
                            .FontSize(8).FontColor(Colors.Grey.Darken2);
                        if (model.TotalAtrasado > 0)
                        {
                            resumo.Item().PaddingTop(6).Text(
                                $"Pendências atrasadas: {Formato.Brl(model.TotalAtrasado)} " +
                                $"+ encargos moratórios (multa 10% e juros 1%/mês pro rata die): {Formato.Brl(model.TotalEncargosMora)}.")
                                .FontColor(Colors.Red.Darken2).FontSize(8.5f);
                        }
                    });

                    col.Item().PaddingTop(6).Text(
                        "Documento emitido eletronicamente pelo sistema de gestão. Os encargos repassados " +
                        "(condomínio e IPTU) são valores de terceiros administrados em nome do proprietário.")
                        .FontSize(7.5f).FontColor(Colors.Grey.Darken2);

                    col.Item().PaddingTop(24).AlignCenter().Text("_____________________________");
                    col.Item().AlignCenter().Text(empresa.Nome).FontSize(8).FontColor(Colors.Grey.Darken2);
                });

                page.Footer().Row(row =>
                {
                    row.RelativeItem().Text($"{empresa.Nome} — {empresa.Endereco}")
                        .FontSize(7f).FontColor(Colors.Grey.Darken2);
                    row.RelativeItem().AlignRight().Text(t =>
                    {
                        t.Span("Página ").FontSize(7.5f).FontColor(Colors.Grey.Darken2);
                        t.CurrentPageNumber();
                        t.Span(" de ").FontSize(7.5f).FontColor(Colors.Grey.Darken2);
                        t.TotalPages();
                    });
                });
            });
        }).GeneratePdf();
    }

    private static void Linha(ColumnDescriptor col, string rotulo, decimal valor)
    {
        col.Item().PaddingTop(3).Row(r =>
        {
            r.RelativeItem().Text(rotulo);
            r.ConstantColumn(100).AlignRight().Text(Formato.Brl(valor));
        });
    }

    private static void RenderTabela(IContainer container, IReadOnlyList<PrestacaoLinha> linhas)
    {
        container.Table(tab =>
        {
            tab.ColumnsDefinition(cd =>
            {
                cd.ConstantColumn(52);
                cd.ConstantColumn(60);
                cd.RelativeColumn(1.1f);
                cd.RelativeColumn(1);
                cd.RelativeColumn(0.8f);
            });

            IContainer Celula(IContainer cell) => cell.Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(4);

            tab.Header(h =>
            {
                h.Cell().Element(Celula).Text("Compet.");
                h.Cell().Element(Celula).Text("Vencim.");
                h.Cell().Element(Celula).Text("Aluguel / situação");
                h.Cell().Element(Celula).AlignRight().Text("Encargos");
                h.Cell().Element(Celula).AlignRight().Text("Mora / acréscimos");
            });

            foreach (var l in linhas)
            {
                var encargos = l.Condominio + l.IPTU;
                var mora = (l.MultaMora ?? 0) + (l.JurosMora ?? 0) + l.Acrescimos;

                tab.Cell().Element(Celula).Text(l.Competencia);
                tab.Cell().Element(Celula).Text(l.Vencimento);
                tab.Cell().Element(Celula).Text($"{Formato.Brl(l.Aluguel)} · {Rotulo(l.Status)}");
                tab.Cell().Element(Celula).AlignRight().Text(encargos > 0 ? Formato.Brl(encargos) : "—");
                tab.Cell().Element(Celula).AlignRight().Text(mora > 0 ? Formato.Brl(mora) : "—");
            }
        });
    }

    private static string Rotulo(string status) => status switch
    {
        "Pago" => "recebido",
        "Atrasado" => "ATRASADO",
        "Pendente" => "a vencer",
        _ => status,
    };
}
