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
    decimal AluguelBruto,
    decimal Condominios,
    decimal IPTU,
    decimal TaxaAdministracao,
    decimal AdditionsReceived,
    IReadOnlyList<InformeImovel> Imoveis)
{
    /// <summary>Third-party charges passed through (condominium + property tax): not income.</summary>
    public decimal ThirdPartyCharges => Condominios + IPTU;

    /// <summary>Lessor taxable income: rent received − administration fee (IRPF/DIMOB).</summary>
    public decimal TaxableIncome => AluguelBruto - TaxaAdministracao;

    /// <summary>Net payout to the owner: taxable income + late-payment additions.</summary>
    public decimal NetPayout => TaxableIncome + AdditionsReceived;

    /// <summary>Legacy name kept for compatibility; use <see cref="NetPayout"/>.</summary>
    public decimal RepasseLiquido => NetPayout;

    /// <summary>Total transferred to the owner: net payout + third-party charges.</summary>
    public decimal TotalTransferred => NetPayout + ThirdPartyCharges;
}

public record InformeImovel(
    string Codigo,
    string Endereco,
    string ContratoNumero,
    decimal Aluguel,
    decimal Condominio,
    decimal IPTU,
    decimal TaxaAdm,
    decimal AdditionsReceived)
{
    public decimal ThirdPartyCharges => Condominio + IPTU;
    public decimal TaxableIncome => Aluguel - TaxaAdm;
    public decimal NetPayout => TaxableIncome + AdditionsReceived;
    public decimal TotalTransferred => NetPayout + ThirdPartyCharges;

    /// <summary>Legacy name kept for compatibility; use <see cref="NetPayout"/>.</summary>
    public decimal Liquido => NetPayout;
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
                // Effective composition per installment (ValorPago from settlement), rounded AwayFromZero.
                var compositions = g.Select(m => FinancialCalculator.Calculate(
                    m.ValorAluguel, m.ValorCondominio, m.ValorIptu, m.ValorPago, m.Taxa)).ToList();
                return new InformeImovel(
                    g.Key.Codigo, g.Key.Endereco, g.Key.Contrato,
                    compositions.Sum(c => c.Rent),
                    compositions.Sum(c => c.CondominiumFee),
                    compositions.Sum(c => c.PropertyTax),
                    compositions.Sum(c => c.AdministrationFee),
                    compositions.Sum(c => c.Additions));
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
            imoveis.Sum(i => i.AdditionsReceived),
            imoveis);

        var nomeArquivo = $"informe-rendimentos-{proprietarioId}-{anoCalendario:0000}.pdf";
        return (pdf.Gerar(model), nomeArquivo);
    }
}
