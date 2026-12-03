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
    decimal RepasseLiquido,
    IReadOnlyList<InformeImovel> Imoveis);

public record InformeImovel(
    string Codigo,
    string Endereco,
    string ContratoNumero,
    decimal Aluguel,
    decimal Condominio,
    decimal IPTU,
    decimal TaxaAdm,
    decimal Liquido);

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
                m.ValorAluguel, m.ValorCondominio, m.ValorIptu,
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
                var aluguel = g.Sum(m => m.ValorAluguel);
                var taxaAdm = Math.Round(aluguel * g.First().Taxa / 100m, 2, MidpointRounding.AwayFromZero);
                var condominio = g.Sum(m => m.ValorCondominio);
                var iptu = g.Sum(m => m.ValorIptu);
                return new InformeImovel(
                    g.Key.Codigo, g.Key.Endereco, g.Key.Contrato,
                    aluguel, condominio, iptu, taxaAdm,
                    aluguel + condominio + iptu - taxaAdm);
            })
            .ToList();

        var aluguelBruto = imoveis.Sum(i => i.Aluguel);
        var condominios = imoveis.Sum(i => i.Condominio);
        var iptuTotal = imoveis.Sum(i => i.IPTU);
        var taxaTotal = imoveis.Sum(i => i.TaxaAdm);

        var model = new InformeModel(
            proprietario.Nome,
            proprietario.CpfCnpj,
            anoCalendario,
            aluguelBruto,
            condominios,
            iptuTotal,
            taxaTotal,
            aluguelBruto + condominios + iptuTotal - taxaTotal,
            imoveis);

        var nomeArquivo = $"informe-rendimentos-{proprietarioId}-{anoCalendario:0000}.pdf";
        return (pdf.Gerar(model), nomeArquivo);
    }
}
