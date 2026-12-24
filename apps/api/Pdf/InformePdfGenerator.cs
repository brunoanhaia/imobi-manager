using ImobiManager.Api.Common;
using ImobiManager.Api.Services;
using Microsoft.Extensions.Options;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ImobiManager.Api.Pdf;

/// <summary>B1 — Informe de rendimentos do locador (ano-calendário) em PDF.</summary>
public class InformePdfGenerator(IOptions<EmpresaOptions> options)
{
    static InformePdfGenerator() => PdfSetup.Inicializar();

    public byte[] Gerar(InformeModel model)
    {
        var empresa = options.Value;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.6f, Unit.Centimetre);
                page.DefaultTextStyle(t => t.FontSize(10f).LineHeight(1.4f));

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

                    col.Item().AlignCenter().Text($"INFORME DE RENDIMENTOS — ANO-CALENDÁRIO {model.AnoCalendario}")
                        .Bold().FontSize(13);

                    col.Item().Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(8).Column(beneficiario =>
                    {
                        void Campo(string rotulo, string valor)
                        {
                            beneficiario.Item().Row(r =>
                            {
                                r.ConstantColumn(130).Text(rotulo).Bold().FontSize(9);
                                r.RelativeItem().Text(valor).FontSize(9);
                            });
                        }
                        Campo("Beneficiário", model.ProprietarioNome);
                        Campo("CPF / CNPJ", model.ProprietarioDocumento ?? "—");
                        Campo("Pagador / fonte", $"{empresa.Nome} — CNPJ {empresa.Cnpj}");
                    });

                    col.Item().Text("Rendimentos de locação no ano-calendário").Bold();
                    col.Item().Table(tab =>
                    {
                        tab.ColumnsDefinition(cd =>
                        {
                            cd.RelativeColumn(1);
                            cd.ConstantColumn(85);
                            cd.ConstantColumn(75);
                            cd.ConstantColumn(95);
                            cd.ConstantColumn(95);
                        });

                        IContainer Celula(IContainer cell) =>
                            cell.Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(5);

                        tab.Header(h =>
                        {
                            h.Cell().Element(Celula).Text("Imóvel / contrato").Bold();
                            h.Cell().Element(Celula).AlignRight().Text("Aluguel").Bold();
                            h.Cell().Element(Celula).AlignRight().Text("Taxa adm.").Bold();
                            h.Cell().Element(Celula).AlignRight().Text("Rend. tributável").Bold();
                            h.Cell().Element(Celula).AlignRight().Text("Encargos terceiros").Bold();
                        });

                        foreach (var imovel in model.Imoveis)
                        {
                            tab.Cell().Element(Celula).Text($"{imovel.Codigo} — {imovel.Endereco} ({imovel.ContratoNumero})", TextStyle.Default.FontSize(8.5f));
                            tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(imovel.Aluguel));
                            tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(imovel.TaxaAdm));
                            tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(imovel.RendimentoTributavel));
                            tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(imovel.EncargosTerceiros));
                        }

                        tab.Cell().Element(Celula).Text("TOTAL").Bold();
                        tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(model.AluguelRecebido)).Bold();
                        tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(model.TaxaAdministracao)).Bold();
                        tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(model.RendimentoTributavel)).Bold();
                        tab.Cell().Element(Celula).AlignRight().Text(Formato.Brl(model.EncargosTerceiros)).Bold();
                    });

                    col.Item().PaddingTop(4).Background(Colors.Grey.Lighten3).Padding(10).Column(resumo =>
                    {
                        void Linha(string rotulo, decimal valor)
                        {
                            resumo.Item().PaddingTop(3).Row(r =>
                            {
                                r.RelativeItem().Text(rotulo);
                                r.ConstantColumn(110).AlignRight().Text(Formato.Brl(valor));
                            });
                        }
                        Linha("Aluguéis recebidos no ano", model.AluguelRecebido);
                        Linha("(−) Taxa de administração retida pela imobiliária", -model.TaxaAdministracao);
                        Linha("= Rendimento tributável (aluguel − taxa)", model.RendimentoTributavel);
                        Linha("Condomínios repassados (encargos de terceiros, não tributáveis)", model.Condominios);
                        Linha("IPTU repassado (encargos de terceiros, não tributáveis)", model.IPTU);
                        if (model.AcrescimosRecebidos != 0)
                            Linha("Acréscimos recebidos (mora e juros)", model.AcrescimosRecebidos);
                        resumo.Item().PaddingTop(6).BorderTop(0.5f).BorderColor(Colors.Grey.Darken1).PaddingTop(6)
                            .Text($"REPASSE LÍQUIDO AO PROPRIETÁRIO NO ANO: {Formato.Brl(model.RepasseLiquido)}")
                            .Bold().FontSize(11);
                        resumo.Item().PaddingTop(2).Text(
                            $"TOTAL TRANSFERIDO NO ANO (inclui encargos de terceiros): {Formato.Brl(model.TotalRepassado)}")
                            .Bold().FontSize(9);
                        resumo.Item().PaddingTop(3).Text(
                            $"Rendimento tributável sujeito à declaração (IRPF/DIMOB): {Formato.Brl(model.RendimentoTributavel)}. " +
                            $"Encargos de terceiros: {Formato.Brl(model.EncargosTerceiros)} (não constituem rendimento).")
                            .FontSize(8).FontColor(Colors.Grey.Darken2);
                    });

                    col.Item().PaddingTop(6).Text(
                        "Documento informativo emitido para fins de declaração de rendimentos do beneficiário. " +
                        "O rendimento tributável corresponde aos aluguéis efetivamente recebidos menos a taxa de administração. " +
                        "Condomínio e IPTU são valores arrecadados em nome de terceiros (condomínio e órgão arrecadador) " +
                        "e não constituem rendimento. Este informe não substitui a declaração DIMOB apresentada à " +
                        "Receita Federal pela fonte pagadora.")
                        .FontSize(7.5f).FontColor(Colors.Grey.Darken2);

                    col.Item().PaddingTop(24).AlignCenter().Text("_____________________________");
                    col.Item().AlignCenter().Text($"{empresa.Nome} — fonte pagadora").FontSize(8).FontColor(Colors.Grey.Darken2);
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
}
