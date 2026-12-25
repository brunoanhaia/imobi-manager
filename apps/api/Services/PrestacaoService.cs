using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Pdf;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Services;

/// <summary>Modelo consolidado para o PDF da prestação de contas (B3).</summary>
public record PrestacaoModel(
    string ProprietarioNome,
    string Periodo,
    decimal AluguelRecebido,
    decimal CondominioRecebido,
    decimal IPTURecebido,
    decimal TaxaAdministracao,
    decimal AdditionsReceived,
    decimal TotalAtrasado,
    decimal TotalEncargosMora,
    IReadOnlyList<PrestacaoImovel> Imoveis)
{
    /// <summary>Third-party charges passed through (condominium + property tax): not income.</summary>
    public decimal ThirdPartyCharges => CondominioRecebido + IPTURecebido;

    /// <summary>Owner taxable income: rent received − administration fee.</summary>
    public decimal TaxableIncome => AluguelRecebido - TaxaAdministracao;

    /// <summary>Net payout to the owner: taxable income + late-payment additions.</summary>
    public decimal NetPayout => TaxableIncome + AdditionsReceived;

    /// <summary>Legacy name kept for compatibility; use <see cref="NetPayout"/>.</summary>
    public decimal RepasseLiquido => NetPayout;

    /// <summary>Total transferred to the owner: net payout + third-party charges.</summary>
    public decimal TotalTransferred => NetPayout + ThirdPartyCharges;
}

public record PrestacaoImovel(
    string Codigo,
    string Endereco,
    string ContratoNumero,
    decimal TaxaPercentual,
    IReadOnlyList<PrestacaoLinha> Recebidas,
    IReadOnlyList<PrestacaoLinha> Pendentes);

public record PrestacaoLinha(
    string Competencia,
    string Vencimento,
    decimal Aluguel,
    decimal Condominio,
    decimal IPTU,
    decimal Additions,
    string Status,
    decimal? MultaMora,
    decimal? JurosMora);

/// <summary>Mensalidade projetada para o relatório.</summary>
internal record PrestacaoMensalidade(
    int ContratoId,
    int ImovelId,
    string ImovelCodigo,
    string Endereco,
    string ContratoNumero,
    decimal Taxa,
    DateOnly Competencia,
    DateOnly Vencimento,
    MensalidadeStatus Status,
    decimal ValorAluguel,
    decimal ValorCondominio,
    decimal ValorIptu,
    decimal? ValorPago);

/// <summary>
/// B3 — Monthly statement to the owner: revenue for the period, administration fee,
/// taxable income, third-party charges passed through and pending items (with late-payment charges).
/// </summary>
public class PrestacaoService(AppDbContext db, PrestacaoPdfGenerator pdf)
{
    public async Task<(byte[] Pdf, string NomeArquivo)> GerarAsync(int proprietarioId, DateOnly competenciaMes)
    {
        var competencia = new DateOnly(competenciaMes.Year, competenciaMes.Month, 1);
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        var proprietario = await db.Pessoas.AsNoTracking().FirstOrDefaultAsync(p => p.Id == proprietarioId)
            ?? throw new NotFoundException("Proprietário não encontrado.");

        var mensalidades = await db.Mensalidades.AsNoTracking()
            .Where(m => m.Contrato!.Imovel!.ProprietarioId == proprietarioId
                && ((m.Competencia == competencia && m.Status != MensalidadeStatus.Pago)
                    || (m.Status == MensalidadeStatus.Pago && m.DataPagamento != null
                        && m.DataPagamento >= competencia && m.DataPagamento < competencia.AddMonths(1))))
            .OrderBy(m => m.Contrato!.ImovelId).ThenBy(m => m.ContratoId).ThenBy(m => m.Sequencia)
            .Select(m => new PrestacaoMensalidade(
                m.ContratoId,
                m.Contrato!.ImovelId,
                m.Contrato.Imovel!.Codigo,
                m.Contrato.Imovel.Logradouro + ", " + m.Contrato.Imovel.Numero,
                m.Contrato.Numero,
                m.Contrato.TaxaAdministracaoPercentual,
                m.Competencia,
                m.Vencimento,
                m.Status,
                m.ValorAluguel,
                m.ValorCondominio,
                m.ValorIptu,
                m.ValorPago))
            .ToListAsync();

        var imoveis = mensalidades
            .GroupBy(m => new { m.ContratoId, m.ImovelId, m.ImovelCodigo, m.Endereco, m.ContratoNumero, m.Taxa })
            .Select(g => new PrestacaoImovel(
                g.Key.ImovelCodigo,
                g.Key.Endereco,
                g.Key.ContratoNumero,
                g.Key.Taxa,
                g.Where(m => m.Status == MensalidadeStatus.Pago)
                    .Select(m => Linha(m, hoje, comMora: false, competencia)).ToList(),
                g.Where(m => m.Status is MensalidadeStatus.Pendente or MensalidadeStatus.Atrasado)
                    .Select(m => Linha(m, hoje, comMora: true, competencia)).ToList()))
            .ToList();

        var recebidas = mensalidades.Where(m => m.Status == MensalidadeStatus.Pago).ToList();
        var atrasadas = mensalidades.Where(m => m.Status == MensalidadeStatus.Atrasado).ToList();

        // Effective composition per installment (ValorPago from settlement), fee rounded AwayFromZero per installment.
        var compositions = recebidas.Select(Compose).ToList();
        var aluguelRecebido = compositions.Sum(c => c.Rent);
        var condominioRecebido = compositions.Sum(c => c.CondominiumFee);
        var iptuRecebido = compositions.Sum(c => c.PropertyTax);
        var taxaAdm = compositions.Sum(c => c.AdministrationFee);
        var additionsReceived = compositions.Sum(c => c.Additions);

        var encargosMora = atrasadas.Sum(m =>
        {
            var (_, multa, juros) = Mora.Calcular(m.Vencimento, Compose(m).TotalReceived, hoje);
            return multa + juros;
        });

        var model = new PrestacaoModel(
            proprietario.Nome,
            $"{Formato.NomeMes(competencia.Month)} de {competencia.Year}",
            aluguelRecebido,
            condominioRecebido,
            iptuRecebido,
            taxaAdm,
            additionsReceived,
            atrasadas.Sum(m => Compose(m).TotalReceived),
            encargosMora,
            imoveis);

        var nomeArquivo = $"prestacao-{proprietarioId}-{competencia.Year:0000}-{competencia.Month:00}.pdf";
        return (pdf.Gerar(model), nomeArquivo);
    }

    private static ParcelComposition Compose(PrestacaoMensalidade m) =>
        FinancialCalculator.Calculate(m.ValorAluguel, m.ValorCondominio, m.ValorIptu, m.ValorPago, m.Taxa);

    private static PrestacaoLinha Linha(PrestacaoMensalidade m, DateOnly hoje, bool comMora, DateOnly competencia)
    {
        var composition = Compose(m);
        decimal? multa = null, juros = null;
        if (comMora && m.Status == MensalidadeStatus.Atrasado)
        {
            var (_, multaM, jurosM) = Mora.Calcular(m.Vencimento, composition.TotalReceived, hoje);
            multa = multaM;
            juros = jurosM;
        }
        var sufixo = m.Competencia < competencia ? " (competência anterior)"
            : m.Competencia > competencia ? " (competência futura)" : "";
        return new PrestacaoLinha(
            $"{Formato.NomeMes(m.Competencia.Month)}/{m.Competencia.Year:0000}" + sufixo,
            m.Vencimento.ToString("dd/MM/yyyy"),
            composition.Rent,
            composition.CondominiumFee,
            composition.PropertyTax,
            composition.Additions,
            m.Status.ToString(),
            multa,
            juros);
    }
}
