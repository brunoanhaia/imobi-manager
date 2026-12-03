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
                (m.Status == MensalidadeStatus.Pendente || m.Status == MensalidadeStatus.Atrasado))
            .SumAsync(m => m.ValorAluguel + m.ValorCondominio + m.ValorIptu);

        var aVencer = await db.Mensalidades
            .Where(m => m.Status == MensalidadeStatus.Pendente &&
                m.Vencimento >= hoje && m.Vencimento <= limiteVencimento)
            .ToListAsync();
        var vencidas = await db.Mensalidades
            .Where(m => (m.Status == MensalidadeStatus.Pendente || m.Status == MensalidadeStatus.Atrasado) &&
                m.Vencimento < hoje)
            .ToListAsync();

        var arrecadadoMes = await db.Mensalidades
            .Where(m => m.Status == MensalidadeStatus.Pago &&
                m.DataPagamento != null && m.DataPagamento >= compAtual)
            .SumAsync(m => m.ValorPago ?? 0);

        var arrecadacao6 = await db.Mensalidades
            .Where(m => m.Status == MensalidadeStatus.Pago && m.Competencia >= compInicial)
            .GroupBy(m => m.Competencia)
            .Select(g => new { Competencia = g.Key, Total = g.Sum(x => x.ValorPago ?? 0m) })
            .ToDictionaryAsync(x => x.Competencia, x => x.Total);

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
            aVencer.Count,
            aVencer.Sum(m => m.ValorTotal),
            vencidas.Count,
            vencidas.Sum(m => m.ValorTotal),
            arrecadadoMes,
            proximasMensalidades,
            contratosAExpirar,
            pendenciasDocumentais,
            arrecadacaoMeses);
    }
}
