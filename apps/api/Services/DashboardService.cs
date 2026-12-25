using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Services;

/// <summary>Indicadores da tela inicial (RF-DASH-01..03).</summary>
public class DashboardService(AppDbContext db, DocumentoService documentoService, LeadService leads)
{
    public async Task<DashboardDto> MontarAsync()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var compAtual = new DateOnly(hoje.Year, hoje.Month, 1);
        var limiteVencimento = hoje.AddDays(30);
        var limiteExpiracao = hoje.AddDays(90);
        var compInicial = compAtual.AddMonths(-5);

        var imoveisDisponiveis = await db.Imoveis.CountAsync(i => i.Status == StatusImovel.Disponivel);
        var imoveisLocados = await db.Imoveis.CountAsync(i => i.Status == StatusImovel.Locado);
        var contratosAtivos = await db.Contratos.CountAsync(c => c.Status == ContratoStatus.Ativo);

        var receitaPrevista = await db.Mensalidades
            .Where(m => m.Competencia == compAtual &&
                (m.Status == MensalidadeStatus.Pendente || m.Status == MensalidadeStatus.Atrasado ||
                 m.Status == MensalidadeStatus.Pago))
            .SumAsync(m => m.ValorAluguel + m.ValorCondominio + m.ValorIptu);

        var aVencerQuery = db.Mensalidades.AsNoTracking()
            .Where(m => m.Status == MensalidadeStatus.Pendente &&
                m.Vencimento >= hoje && m.Vencimento <= limiteVencimento);
        var aVencer = await aVencerQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Total = g.Sum(m => (decimal?)(m.ValorAluguel + m.ValorCondominio + m.ValorIptu)) ?? 0m
            })
            .FirstOrDefaultAsync();
        var aVencerCount = aVencer?.Count ?? 0;
        var aVencerTotal = aVencer?.Total ?? 0m;

        var vencidasQuery = db.Mensalidades.AsNoTracking()
            .Where(m => (m.Status == MensalidadeStatus.Pendente || m.Status == MensalidadeStatus.Atrasado) &&
                m.Vencimento < hoje);
        var vencidas = await vencidasQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Total = g.Sum(m => (decimal?)(m.ValorAluguel + m.ValorCondominio + m.ValorIptu)) ?? 0m
            })
            .FirstOrDefaultAsync();
        var vencidasCount = vencidas?.Count ?? 0;
        var vencidasTotal = vencidas?.Total ?? 0m;

        // Both indicators use cash basis (payment month), bounded by [start, next month).
        var fimMesExcl = compAtual.AddMonths(1);
        var arrecadadoMes = await db.Mensalidades
            .Where(m => m.Status == MensalidadeStatus.Pago &&
                m.DataPagamento != null && m.DataPagamento >= compAtual && m.DataPagamento < fimMesExcl)
            .SumAsync(m => (decimal?)(m.ValorPago ?? 0m)) ?? 0m;

        var arrecadacao6Raw = await db.Mensalidades
            .Where(m => m.Status == MensalidadeStatus.Pago &&
                m.DataPagamento != null && m.DataPagamento >= compInicial && m.DataPagamento < fimMesExcl)
            .GroupBy(m => new { m.DataPagamento!.Value.Year, m.DataPagamento!.Value.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(x => x.ValorPago ?? 0m) })
            .ToListAsync();
        var arrecadacao6 = arrecadacao6Raw
            .ToDictionary(x => new DateOnly(x.Year, x.Month, 1), x => x.Total);

        var arrecadacaoMeses = Enumerable.Range(0, 6)
            .Select(i =>
            {
                var comp = compInicial.AddMonths(i);
                return new ArrecadacaoMesDto(
                    $"{comp.Year:0000}-{comp.Month:00}",
                    arrecadacao6.TryGetValue(comp, out var total) ? total : 0m);
            })
            .ToList();

        var proximasMensalidades = await db.Mensalidades.AsNoTracking()
            .Where(m => (m.Status == MensalidadeStatus.Pendente || m.Status == MensalidadeStatus.Atrasado) &&
                m.Vencimento >= hoje)
            .OrderBy(m => m.Vencimento)
            .Take(8)
            .Select(m => new MensalidadeVencendoDto(
                m.Id,
                m.ContratoId,
                m.Contrato!.Partes.Where(p => p.Papel == PartePapel.Locatario)
                    .Select(p => p.Pessoa!.Nome).FirstOrDefault() ?? "—",
                m.Contrato.Imovel!.Logradouro + ", " + m.Contrato.Imovel.Numero,
                m.Vencimento,
                m.ValorAluguel + m.ValorCondominio + m.ValorIptu,
                m.Status))
            .ToListAsync();

        var contratosExpirandoRaw = await db.Contratos.AsNoTracking()
            .Where(c => c.Status == ContratoStatus.Ativo &&
                c.DataFim >= hoje && c.DataFim <= limiteExpiracao)
            .OrderBy(c => c.DataFim)
            .Take(10)
            .Select(c => new
            {
                c.Id,
                ContratoNumero = c.Numero,
                Logradouro = c.Imovel!.Logradouro,
                EnderecoNumero = c.Imovel.Numero,
                c.DataFim,
                Locatario = c.Partes.Where(p => p.Papel == PartePapel.Locatario)
                    .Select(p => p.Pessoa!.Nome).FirstOrDefault(),
                c.ValorAluguel
            })
            .ToListAsync();

        var contratosAExpirar = contratosExpirandoRaw
            .Select(c => new ContratoExpirandoDto(
                c.Id,
                c.ContratoNumero,
                $"{c.Logradouro}, {c.EnderecoNumero}",
                c.Locatario ?? "—",
                c.DataFim,
                c.DataFim.DayNumber - hoje.DayNumber,
                c.ValorAluguel))
            .ToList();

        var pendenciasDocumentais = await documentoService.PendenciasGeraisAsync();

        return new DashboardDto(
            imoveisDisponiveis,
            imoveisLocados,
            contratosAtivos,
            await leads.ContarNovosAsync(),
            receitaPrevista,
            aVencerCount,
            aVencerTotal,
            vencidasCount,
            vencidasTotal,
            arrecadadoMes,
            proximasMensalidades,
            contratosAExpirar,
            pendenciasDocumentais,
            arrecadacaoMeses);
    }
}
