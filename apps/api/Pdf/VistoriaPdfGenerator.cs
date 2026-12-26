using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;
using Microsoft.Extensions.Options;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ImobiManager.Api.Pdf;

/// <summary>B5 — Laudo de vistoria de entrada/saída em PDF.</summary>
public class VistoriaPdfGenerator(IOptions<EmpresaOptions> options)
{
    static VistoriaPdfGenerator() => PdfSetup.Inicializar();

    public byte[] Gerar(Vistoria vistoria)
    {
        var empresa = options.Value;
        var contrato = vistoria.Contrato!;
        var imovel = contrato.Imovel!;
        var locatario = contrato.Partes.FirstOrDefault(p => p.Papel == PartePapel.Locatario)?.Pessoa;
        var tipo = vistoria.Tipo == VistoriaTipo.Entrada ? "ENTRADA" : "SAÍDA";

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

                    col.Item().AlignCenter().Text($"LAUDO DE VISTORIA — {tipo}").Bold().FontSize(13);
                    col.Item().AlignCenter()
                        .Text($"Contrato {contrato.Numero} — referência: {Formato.DataExtenso(vistoria.Data)}")
                        .FontSize(9).FontColor(Colors.Grey.Darken2);

                    col.Item().Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(8).Column(info =>
                    {
                        void Campo(string rotulo, string valor)
                        {
                            info.Item().Row(r =>
                            {
                                r.ConstantColumn(120).Text(rotulo).Bold().FontSize(9);
                                r.RelativeItem().Text(valor).FontSize(9);
                            });
                        }
                        Campo("Imóvel", $"{imovel.Logradouro}, {imovel.Numero} — {imovel.Bairro}, {imovel.Cidade}/{imovel.Uf}");
                        Campo("Locatário", locatario?.Nome ?? "—");
                        Campo("Contrato", $"{contrato.Numero} · vigência {contrato.DataInicio:dd/MM/yyyy} a {contrato.DataFim:dd/MM/yyyy}");
                        Campo("Situação", vistoria.Status == VistoriaStatus.Realizada
                            ? $"Realizada em {vistoria.RealizadaEm?.ToLocalTime():dd/MM/yyyy HH:mm}"
                            : "Agendada (pré-laudo)");
                        if (!string.IsNullOrWhiteSpace(vistoria.AcompanhanteLocatario))
                            Campo("Acompanhante", vistoria.AcompanhanteLocatario);
                    });

                    col.Item().Text("Ambientes vistoriados").Bold();
                    col.Item().Table(tab =>
                    {
                        tab.ColumnsDefinition(cd => { cd.RelativeColumn(1); cd.RelativeColumn(3); });
                        IContainer Celula(IContainer cell) =>
                            cell.Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(5);

                        tab.Header(h =>
                        {
                            h.Cell().Element(Celula).Text("Ambiente").Bold();
                            h.Cell().Element(Celula).Text("Estado / observações").Bold();
                        });

                        foreach (var item in vistoria.Itens.OrderBy(i => i.Id))
                        {
                            tab.Cell().Element(Celula).Text(item.Comodo);
                            tab.Cell().Element(Celula).Text(item.Descricao);
                        }
                    });

                    if (!string.IsNullOrWhiteSpace(vistoria.ObservacoesGerais))
                    {
                        col.Item().PaddingTop(4).Text("Observações gerais").Bold();
                        col.Item().Text(vistoria.ObservacoesGerais);
                    }

                    if (vistoria.Fotos.Count > 0)
                    {
                        col.Item().PaddingTop(6).Text($"Registro fotográfico ({vistoria.Fotos.Count} fotos)").Bold();
                        col.Item().PaddingTop(2).Column(grid =>
                        {
                            const int porLinha = 3;
                            var fotos = vistoria.Fotos.OrderBy(f => f.Ordem).ToList();
                            for (var i = 0; i < fotos.Count; i += porLinha)
                            {
                                grid.Item().PaddingBottom(4).Row(row =>
                                {
                                    for (var j = 0; j < porLinha; j++)
                                    {
                                        if (j > 0) row.ConstantItem(6);
                                        var foto = i + j < fotos.Count ? fotos[i + j] : null;
                                        row.RelativeItem().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).MinHeight(28)
                                            .Text(foto is null ? string.Empty : $"Foto {foto.Ordem + 1} — {foto.NomeArquivo}")
                                            .FontSize(8).FontColor(Colors.Grey.Darken2);
                                    }
                                });
                            }
                        });
                        col.Item().Text(
                                "As fotos estão anexadas ao registro digital no sistema; este laudo referencia a ordem de cada uma.")
                            .FontSize(7.5f).FontColor(Colors.Grey.Darken2);
                    }

                    col.Item().PaddingTop(12).Text(
                        "As partes declaram que o imóvel foi entregue/recebido nas condições descritas neste laudo, " +
                        "salvo as observações registradas, respondendo o locatário por danos não decorrentes do uso normal.")
                        .FontSize(8.5f).FontColor(Colors.Grey.Darken2);

                    col.Item().PaddingTop(26).Row(row =>
                    {
                        row.RelativeItem().Column(s =>
                        {
                            s.Item().AlignCenter().Text("_____________________________");
                            s.Item().AlignCenter().Text("Imobiliária / locador").FontSize(8);
                        });
                        row.ConstantItem(24);
                        row.RelativeItem().Column(s =>
                        {
                            s.Item().AlignCenter().Text("_____________________________");
                            s.Item().AlignCenter().Text("Locatário").FontSize(8);
                        });
                    });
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
