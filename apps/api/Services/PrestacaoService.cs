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
    decimal RepasseLiquido,
    decimal TotalAtrasado,
    decimal TotalEncargosMora,
    IReadOnlyList<PrestacaoImovel> Imoveis);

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
    string Status,
    decimal? MultaMora,
    decimal? JurosMora);

/// <summary>Mensalidade projetada para o relatório.</summary>
internal record PrestacaoMensalidade(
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
    decimal ValorIptu);

/// <summary>
/// B3 — Prestação de contas mensal ao proprietário: receitas da competência,
/// taxa de administração, repasse líquido e situação das pendências (com mora).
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
            .Where(m => m.Competencia == competencia
                && m.Contrato!.Imovel!.ProprietarioId == proprietarioId)
            .OrderBy(m => m.Contrato!.ImovelId).ThenBy(m => m.Sequencia)
            .Select(m => new PrestacaoMensalidade(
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
                m.ValorIptu))
            .ToListAsync();

        var imoveis = mensalidades
            .GroupBy(m => new { m.ImovelId, m.ImovelCodigo, m.Endereco })
            .Select(g => new PrestacaoImovel(
                g.Key.ImovelCodigo,
                g.Key.Endereco,
                g.First().ContratoNumero,
                g.First().Taxa,
                g.Where(m => m.Status == MensalidadeStatus.Pago).Select(m => Linha(m, hoje, comMora: false)).ToList(),
                g.Where(m => m.Status is MensalidadeStatus.Pendente or MensalidadeStatus.Atrasado)
                    .Select(m => Linha(m, hoje, comMora: true)).ToList()))
            .ToList();

        var recebidas = mensalidades.Where(m => m.Status == MensalidadeStatus.Pago).ToList();
        var atrasadas = mensalidades.Where(m => m.Status == MensalidadeStatus.Atrasado).ToList();

        var aluguelRecebido = recebidas.Sum(m => m.ValorAluguel);
        var condominioRecebido = recebidas.Sum(m => m.ValorCondominio);
        var iptuRecebido = recebidas.Sum(m => m.ValorIptu);

        // Taxa de administração por percentual (pode diferir entre contratos).
        var taxaAdm = mensalidades
            .Where(m => m.Status == MensalidadeStatus.Pago)
            .GroupBy(m => m.Taxa)
            .Sum(g => Math.Round(g.Sum(m => m.ValorAluguel) * g.Key / 100m, 2, MidpointRounding.AwayFromZero));

        var encargosMora = atrasadas.Sum(m =>
        {
            var (_, multa, juros) = Mora.Calcular(m.Vencimento, m.ValorAluguel + m.ValorCondominio + m.ValorIptu, hoje);
            return multa + juros;
        });

        var model = new PrestacaoModel(
            proprietario.Nome,
            $"{Formato.NomeMes(competencia.Month)} de {competencia.Year}",
            aluguelRecebido,
            condominioRecebido,
            iptuRecebido,
            taxaAdm,
            aluguelRecebido + condominioRecebido + iptuRecebido - taxaAdm,
            atrasadas.Sum(m => m.ValorAluguel + m.ValorCondominio + m.ValorIptu),
            encargosMora,
            imoveis);

        var nomeArquivo = $"prestacao-{proprietarioId}-{competencia.Year:0000}-{competencia.Month:00}.pdf";
        return (pdf.Gerar(model), nomeArquivo);
    }

    private static PrestacaoLinha Linha(PrestacaoMensalidade m, DateOnly hoje, bool comMora)
    {
        decimal? multa = null, juros = null;
        if (comMora && m.Status == MensalidadeStatus.Atrasado)
        {
            var (_, multaM, jurosM) = Mora.Calcular(m.Vencimento, m.ValorAluguel + m.ValorCondominio + m.ValorIptu, hoje);
            multa = multaM;
            juros = jurosM;
        }
        return new PrestacaoLinha(
            $"{Formato.NomeMes(m.Competencia.Month)}/{m.Competencia.Year:0000}",
            m.Vencimento.ToString("dd/MM/yyyy"),
            m.ValorAluguel,
            m.ValorCondominio,
            m.ValorIptu,
            m.Status.ToString(),
            multa,
            juros);
    }
}
