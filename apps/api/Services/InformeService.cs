using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Pdf;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Services;

/// <summary>Modelo consolidado para o PDF do informe de rendimentos (B1).</summary>
public record InformeModel(
    string ProprietarioNome,
    string? ProprietarioDocumento,
    int AnoCalendario,
    decimal AluguelRecebido,
    decimal Condominios,
    decimal IPTU,
    decimal TaxaAdministracao,
    decimal AcrescimosRecebidos,
    IReadOnlyList<InformeImovel> Imoveis)
{
    public decimal AluguelBruto => AluguelRecebido;

    /// <summary>Encargos de terceiros repassados (condomínio + IPTU): não constituem rendimento.</summary>
    public decimal EncargosTerceiros => Condominios + IPTU;

    /// <summary>Rendimento tributável do locador: aluguel recebido − taxa de administração (IRPF/DIMOB).</summary>
    public decimal RendimentoTributavel => AluguelRecebido - TaxaAdministracao;

    /// <summary>Repasse líquido ao proprietário: rendimento tributável + acréscimos de mora.</summary>
    public decimal RepasseLiquido => RendimentoTributavel + AcrescimosRecebidos;

    /// <summary>Total transferido ao proprietário: repasse líquido + encargos de terceiros.</summary>
    public decimal TotalRepassado => RepasseLiquido + EncargosTerceiros;
}

public record InformeImovel(
    string Codigo,
    string Endereco,
    string ContratoNumero,
    decimal Aluguel,
    decimal Condominio,
    decimal IPTU,
    decimal TaxaAdm,
    decimal AcrescimosRecebidos)
{
    public decimal EncargosTerceiros => Condominio + IPTU;
    public decimal RendimentoTributavel => Aluguel - TaxaAdm;
    public decimal RepasseLiquido => RendimentoTributavel + AcrescimosRecebidos;
    public decimal TotalRepassado => RepasseLiquido + EncargosTerceiros;
    public decimal Liquido => RepasseLiquido;
}

/// <summary>
/// B1 — Informe de rendimentos ao locador (ano-calendário): rendas de locação
/// efetivamente pagas no ano, encargos de terceiros e taxa de administração.
/// Documento informativo para o IR do beneficiário — não substitui o DIMOB.
/// </summary>
public class InformeService(AppDbContext db, InformePdfGenerator pdf)
{
    public async Task<(byte[] Pdf, string NomeArquivo)> GerarAsync(int proprietarioId, int anoCalendario)
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        if (anoCalendario < 2000 || anoCalendario > hoje.Year)
            throw new ValidationException("Ano-calendário inválido para o informe de rendimentos.");

        var proprietario = await db.Pessoas.AsNoTracking().FirstOrDefaultAsync(p => p.Id == proprietarioId)
            ?? throw new NotFoundException("Proprietário não encontrado.");

        var inicio = new DateOnly(anoCalendario, 1, 1);
        var fim = new DateOnly(anoCalendario, 12, 31);

        // Rendas efetivamente pagas no ano-calendário (data do pagamento).
        var mensalidades = await db.Mensalidades.AsNoTracking()
            .Where(m => m.Status == MensalidadeStatus.Pago
                && m.DataPagamento != null
                && m.DataPagamento >= inicio && m.DataPagamento <= fim
                && m.Contrato!.Imovel!.ProprietarioId == proprietarioId)
            .OrderBy(m => m.Contrato!.ImovelId).ThenBy(m => m.Sequencia)
            .Select(m => new
            {
                m.ValorAluguel, m.ValorCondominio, m.ValorIptu, m.ValorPago,
                Taxa = m.Contrato!.TaxaAdministracaoPercentual,
                ImovelId = m.Contrato.ImovelId,
                Codigo = m.Contrato.Imovel!.Codigo,
                Endereco = m.Contrato.Imovel.Logradouro + ", " + m.Contrato.Imovel.Numero,
                Contrato = m.Contrato.Numero,
            })
            .ToListAsync();

        var imoveis = mensalidades
            .GroupBy(m => new { m.ImovelId, m.Codigo, m.Endereco, m.Contrato })
            .Select(g =>
            {
                // Composição efetiva por parcela (ValorPago da baixa), arredondada AwayFromZero.
                var composicoes = g.Select(m => CalculadoraFinanceira.Calcular(
                    m.ValorAluguel, m.ValorCondominio, m.ValorIptu, m.ValorPago, m.Taxa)).ToList();
                return new InformeImovel(
                    g.Key.Codigo, g.Key.Endereco, g.Key.Contrato,
                    composicoes.Sum(c => c.Aluguel),
                    composicoes.Sum(c => c.Condominio),
                    composicoes.Sum(c => c.Iptu),
                    composicoes.Sum(c => c.TaxaAdministracao),
                    composicoes.Sum(c => c.Acrescimos));
            })
            .ToList();

        var model = new InformeModel(
            proprietario.Nome,
            proprietario.CpfCnpj,
            anoCalendario,
            imoveis.Sum(i => i.Aluguel),
            imoveis.Sum(i => i.Condominio),
            imoveis.Sum(i => i.IPTU),
            imoveis.Sum(i => i.TaxaAdm),
            imoveis.Sum(i => i.AcrescimosRecebidos),
            imoveis);

        var nomeArquivo = $"informe-rendimentos-{proprietarioId}-{anoCalendario:0000}.pdf";
        return (pdf.Gerar(model), nomeArquivo);
    }
}
