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
    decimal AcrescimosRecebidos,
    decimal TotalAtrasado,
    decimal TotalEncargosMora,
    IReadOnlyList<PrestacaoImovel> Imoveis)
{
    /// <summary>Encargos de terceiros repassados (condomínio + IPTU): não constituem rendimento.</summary>
    public decimal EncargosTerceiros => CondominioRecebido + IPTURecebido;

    /// <summary>Rendimento tributável do proprietário: aluguel recebido − taxa de administração.</summary>
    public decimal RendimentoTributavel => AluguelRecebido - TaxaAdministracao;

    /// <summary>Repasse líquido ao proprietário: rendimento tributável + acréscimos de mora.</summary>
    public decimal RepasseLiquido => RendimentoTributavel + AcrescimosRecebidos;

    /// <summary>Total transferido ao proprietário: repasse líquido + encargos de terceiros.</summary>
    public decimal TotalRepassado => RepasseLiquido + EncargosTerceiros;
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
    decimal Acrescimos,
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
    decimal ValorIptu,
    decimal? ValorPago);

/// <summary>
/// B3 — Prestação de contas mensal ao proprietário: receitas da competência,
/// taxa de administração, rendimento tributável, encargos de terceiros repassados
/// e situação das pendências (com mora).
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
                m.ValorIptu,
                m.ValorPago))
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

        // Composição efetiva por parcela (ValorPago da baixa), taxa arredondada AwayFromZero por parcela.
        var composicoes = recebidas.Select(Compor).ToList();
        var aluguelRecebido = composicoes.Sum(c => c.Aluguel);
        var condominioRecebido = composicoes.Sum(c => c.Condominio);
        var iptuRecebido = composicoes.Sum(c => c.Iptu);
        var taxaAdm = composicoes.Sum(c => c.TaxaAdministracao);
        var acrescimosRecebidos = composicoes.Sum(c => c.Acrescimos);

        var encargosMora = atrasadas.Sum(m =>
        {
            var (_, multa, juros) = Mora.Calcular(m.Vencimento, Compor(m).TotalRecebido, hoje);
            return multa + juros;
        });

        var model = new PrestacaoModel(
            proprietario.Nome,
            $"{Formato.NomeMes(competencia.Month)} de {competencia.Year}",
            aluguelRecebido,
            condominioRecebido,
            iptuRecebido,
            taxaAdm,
            acrescimosRecebidos,
            atrasadas.Sum(m => Compor(m).TotalRecebido),
            encargosMora,
            imoveis);

        var nomeArquivo = $"prestacao-{proprietarioId}-{competencia.Year:0000}-{competencia.Month:00}.pdf";
        return (pdf.Gerar(model), nomeArquivo);
    }

    private static ComposicaoFinanceira Compor(PrestacaoMensalidade m) =>
        CalculadoraFinanceira.Calcular(m.ValorAluguel, m.ValorCondominio, m.ValorIptu, m.ValorPago, m.Taxa);

    private static PrestacaoLinha Linha(PrestacaoMensalidade m, DateOnly hoje, bool comMora)
    {
        var comp = Compor(m);
        decimal? multa = null, juros = null;
        if (comMora && m.Status == MensalidadeStatus.Atrasado)
        {
            var (_, multaM, jurosM) = Mora.Calcular(m.Vencimento, comp.TotalRecebido, hoje);
            multa = multaM;
            juros = jurosM;
        }
        return new PrestacaoLinha(
            $"{Formato.NomeMes(m.Competencia.Month)}/{m.Competencia.Year:0000}",
            m.Vencimento.ToString("dd/MM/yyyy"),
            comp.Aluguel,
            comp.Condominio,
            comp.Iptu,
            comp.Acrescimos,
            m.Status.ToString(),
            multa,
            juros);
    }
}
