using System.Text;
using ImobiManager.Api.Common;
using ImobiManager.Api.Domain;
using Microsoft.Extensions.Options;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ImobiManager.Api.Pdf;

/// <summary>Dados da imobiliária emitente, usados em contratos e recibos.</summary>
public class EmpresaOptions
{
    public string Nome { get; set; } = "Imobiliária";
    public string Cnpj { get; set; } = string.Empty;
    public string Crecci { get; set; } = string.Empty;
    public string Telefone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Endereco { get; set; } = string.Empty;
}

/// <summary>RF-CONT-05: contrato de locação em PDF (QuestPDF).</summary>
public class ContratoPdfGenerator(IOptions<EmpresaOptions> options)
{
    static ContratoPdfGenerator() => PdfSetup.Inicializar();

    public byte[] Gerar(Contrato contrato)
    {
        var empresa = options.Value;
        var imovel = contrato.Imovel!;
        var locador = imovel.Proprietario!;
        var locatarios = contrato.Partes.Where(p => p.Papel == PartePapel.Locatario).Select(p => p.Pessoa!).ToList();
        var fiadores = contrato.Partes.Where(p => p.Papel == PartePapel.Fiador).Select(p => p.Pessoa!).ToList();

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.MarginHorizontal(2, Unit.Centimetre);
                page.MarginVertical(1.8f, Unit.Centimetre);
                page.DefaultTextStyle(t => t.FontSize(10f).LineHeight(1.4f));

                page.Header().Column(col =>
                {
                    col.Item().AlignCenter().Text(empresa.Nome.ToUpperInvariant()).Bold().FontSize(11);
                    col.Item().AlignCenter()
                        .Text($"CNPJ {empresa.Cnpj} — CRECI {empresa.Crecci} — {empresa.Telefone} — {empresa.Email}")
                        .FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                    col.Item().PaddingTop(3).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(8);

                    col.Item().AlignCenter().PaddingBottom(2).Text("CONTRATO DE LOCAÇÃO").Bold().FontSize(14);
                    col.Item().AlignCenter()
                        .Text($"Contrato nº {contrato.Numero} — regido pela Lei nº 8.245, de 15/10/1991")
                        .FontSize(8.5f).FontColor(Colors.Grey.Darken2);

                    // ---- Qualificação das partes
                    col.Item().PaddingTop(4).Text("QUALIFICAÇÃO DAS PARTES").Bold().Underline();
                    col.Item().Text($"LOCADOR: {Qualificacao(locador)}");

                    foreach (var locatario in locatarios)
                        col.Item().Text($"LOCATÁRIO: {Qualificacao(locatario)}");

                    foreach (var fiador in fiadores)
                        col.Item().Text($"FIADOR: {Qualificacao(fiador)}");

                    // ---- Objeto (endereço completo)
                    col.Item().PaddingTop(6).Text("Objeto da locação").Bold();
                    col.Item().Text(
                        $"Imóvel sito em {imovel.Logradouro}, {imovel.Numero}" +
                        (string.IsNullOrWhiteSpace(imovel.Complemento) ? "" : $", {imovel.Complemento}") +
                        $", bairro {imovel.Bairro}, {imovel.Cidade}/{imovel.Uf}, CEP {imovel.Cep}" +
                        (string.IsNullOrWhiteSpace(imovel.CondominioNome) ? "" : $" — {imovel.CondominioNome}") +
                        $". Código interno: {imovel.Codigo}.");

                    // ---- Cláusulas
                    col.Item().PaddingTop(8).Text("CLÁUSULAS CONTRATUAIS").Bold().Underline();
                    foreach (var (titulo, texto) in Secoes(contrato.ClausulasTexto))
                    {
                        col.Item().PaddingTop(6).Column(s =>
                        {
                            s.Item().Text($"Cláusula {titulo}").Bold().FontSize(9.5f);
                            s.Item().Text(texto);
                        });
                    }

                    // ---- Encerramento e assinaturas
                    col.Item().PaddingTop(14).Text(
                        "E, por estarem justas e contratadas, as partes assinam o presente instrumento em 2 (duas) " +
                        $"vias de igual teor e forma, na cidade de {imovel.Cidade}/{imovel.Uf}, em " +
                        $"{Formato.DataExtenso(DateOnly.FromDateTime(DateTime.UtcNow))}.");

                    col.Item().PaddingTop(18).Row(row =>
                    {
                        row.RelativeItem().Column(s =>
                        {
                            s.Item().AlignCenter().Text("_____________________________");
                            s.Item().AlignCenter().Text("LOCADOR").FontSize(8);
                        });
                        row.ConstantItem(24);
                        row.RelativeItem().Column(s =>
                        {
                            s.Item().AlignCenter().Text("_____________________________");
                            s.Item().AlignCenter().Text("LOCATÁRIO").FontSize(8);
                        });
                    });

                    if (fiadores.Count > 0)
                    {
                        col.Item().PaddingTop(14).Row(row =>
                        {
                            foreach (var fiador in fiadores)
                            {
                                row.RelativeItem().Column(s =>
                                {
                                    s.Item().AlignCenter().Text("_____________________________");
                                    s.Item().AlignCenter().Text("FIADOR").FontSize(8);
                                });
                                row.ConstantItem(24);
                            }
                        });
                    }

                    col.Item().PaddingTop(18).Text("Testemunhas:").FontSize(9);
                    col.Item().PaddingTop(4).Text("1. _____________________________            2. _____________________________").FontSize(9);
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

    /// <summary>Divide o texto consolidado ("## nª — TÍTULO\ntexto") em seções.</summary>
    internal static List<(string Titulo, string Texto)> Secoes(string clausulasTexto)
        => clausulasTexto
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(secao =>
            {
                var idx = secao.IndexOf('\n');
                var cabecalho = idx < 0 ? secao : secao[..idx];
                var titulo = cabecalho.StartsWith("## ") ? cabecalho[3..] : cabecalho;
                var texto = idx < 0 ? string.Empty : secao[(idx + 1)..].Trim();
                return (titulo, texto);
            })
            .ToList();

    private static string Qualificacao(Pessoa p)
    {
        var sb = new StringBuilder();
        sb.Append(p.Nome);

        if (p.TipoPessoa == TipoPessoa.Juridica)
        {
            sb.Append($", pessoa jurídica, inscrita no CNPJ sob nº {p.CpfCnpj ?? "—"}");
        }
        else
        {
            sb.Append($", {(string.IsNullOrWhiteSpace(p.Nacionalidade) ? "brasileiro(a)" : p.Nacionalidade)}");
            if (!string.IsNullOrWhiteSpace(p.EstadoCivil)) sb.Append($", {p.EstadoCivil}");
            if (!string.IsNullOrWhiteSpace(p.Profissao)) sb.Append($", {p.Profissao}");
            sb.Append($", portador(a) do RG nº {p.Rg ?? "—"}");
            if (!string.IsNullOrWhiteSpace(p.OrgaoEmissor)) sb.Append($" {p.OrgaoEmissor}");
            sb.Append($", inscrito(a) no CPF sob nº {p.CpfCnpj ?? "—"}");
        }

        if (!string.IsNullOrWhiteSpace(p.EnderecoLogradouro))
        {
            sb.Append($", residente e domiciliado(a) em {p.EnderecoLogradouro}");
            if (!string.IsNullOrWhiteSpace(p.EnderecoNumero)) sb.Append($", {p.EnderecoNumero}");
            if (!string.IsNullOrWhiteSpace(p.EnderecoComplemento)) sb.Append($", {p.EnderecoComplemento}");
            if (!string.IsNullOrWhiteSpace(p.EnderecoBairro)) sb.Append($", {p.EnderecoBairro}");
            if (!string.IsNullOrWhiteSpace(p.EnderecoCidade)) sb.Append($", {p.EnderecoCidade}");
            if (!string.IsNullOrWhiteSpace(p.EnderecoUf)) sb.Append($"/{p.EnderecoUf}");
        }

        sb.Append('.');
        return sb.ToString();
    }
}
