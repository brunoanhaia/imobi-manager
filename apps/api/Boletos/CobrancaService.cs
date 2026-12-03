using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Boletos;

/// <summary>Configuração do gateway de cobranças (B2). Inativo por padrão: emissões simuladas.</summary>
public class BoletoOptions
{
    /// <summary>Gateway ativo com credenciais reais; false → emissões simuladas e registradas.</summary>
    public bool Ativo { get; set; } = false;
    /// <summary>"Simulado" (padrão). Futuro: "Efi", "PjBank", "Cora"… (ativação aguarda credenciais).</summary>
    public string Provedor { get; set; } = "Simulado";
    public string Endpoint { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>Dados mínimos que um gateway precisa para emitir a cobrança.</summary>
public record CobrancaDados(int CobrancaId, decimal Valor, DateOnly Vencimento, string PagadorNome);

public interface IBoletoGateway
{
    string Provedor { get; }
    Task<(string? LinhaDigitavel, string? PixCopiaECola)> EmitirAsync(CobrancaDados dados, CobrancaVia via);
}

/// <summary>
/// Gateway de demonstração: gera linha digitável de 47 dígitos e PIX plausíveis de forma
/// determinística. A cobrança fica marcada como SIMULADA — ninguém consegue pagá-la de verdade.
/// </summary>
public class GatewaySimulado : IBoletoGateway
{
    public string Provedor => "Simulado";

    public Task<(string? LinhaDigitavel, string? PixCopiaECola)> EmitirAsync(CobrancaDados dados, CobrancaVia via)
    {
        if (via == CobrancaVia.Boleto)
        {
            return Task.FromResult<(string?, string?)>((LinhaDigitavel(dados), null));
        }
        return Task.FromResult<(string?, string?)>((null, PixCopiaECola(dados)));
    }

    /// <summary>47 posições numéricas, determinísticas por cobrança (formato visual de boleto).</summary>
    internal static string LinhaDigitavel(CobrancaDados dados)
    {
        var random = new Random(dados.CobrancaId * 7919 + (int)(dados.Valor * 100));
        var digitos = new string(Enumerable.Range(0, 47).Select(_ => random.Next(10).ToString()[0]).ToArray());
        return $"{digitos[..5]}.{digitos[5..10]} {digitos[10..15]}.{digitos[15..21]} " +
               $"{digitos[21..26]}.{digitos[26..32]} {digitos[32..47]}";
    }

    /// <summary>Código PIX copia-e-cola plausível (prefixo EMV real "000201") com sufixo simulado.</summary>
    internal static string PixCopiaECola(CobrancaDados dados)
    {
        var random = new Random(dados.CobrancaId * 104729 + (int)(dados.Valor * 100));
        var corpo = new string(Enumerable.Range(0, 66).Select(_ => (char)('0' + random.Next(10))).ToArray());
        var valor = dados.Valor.ToString("0.00").Replace(",", ".");
        return $"00020126SIMULADA-NAO-PAGAVEL{valor:000000000}6304{corpo}";
    }
}

/// <summary>Serviço de emissão e histórico de cobranças por mensalidade (B2).</summary>
public class CobrancaService(AppDbContext db, IOptions<BoletoOptions> opts, ICurrentUser currentUser)
{
    public async Task<Cobranca> EmitirAsync(int mensalidadeId, CobrancaVia via)
    {
        var mensalidade = await db.Mensalidades
            .Include(m => m.Contrato!).ThenInclude(c => c.Partes).ThenInclude(p => p.Pessoa!)
            .FirstOrDefaultAsync(m => m.Id == mensalidadeId)
            ?? throw new NotFoundException("Mensalidade não encontrada.");

        if (mensalidade.Status is not (MensalidadeStatus.Pendente or MensalidadeStatus.Atrasado))
            throw new ConflictException("Cobrança só pode ser emitida para mensalidade pendente ou atrasada.");

        var opcoes = opts.Value;
        IBoletoGateway gateway = opcoes.Provedor.Equals("Simulado", StringComparison.OrdinalIgnoreCase)
            ? new GatewaySimulado()
            : throw new AppException(501,
                $"Provedor de cobrança '{opcoes.Provedor}' ainda não integrado — a ativação aguarda credenciais/configuração.");

        var simulada = !opcoes.Ativo;

        var cobranca = new Cobranca
        {
            MensalidadeId = mensalidadeId,
            Via = via,
            Status = CobrancaStatus.Emitida,
            Vencimento = mensalidade.Vencimento,
            Valor = mensalidade.ValorTotal,
            Provedor = gateway.Provedor,
            Simulada = simulada,
            Observacao = simulada
                ? "Cobrança SIMULADA (gateway inativo) — configure Boletos:Ativo e o provedor para emissão real."
                : null,
            EmitidaPorId = currentUser.Id,
        };

        var (linha, pix) = await gateway.EmitirAsync(
            new CobrancaDados(cobranca.Id, cobranca.Valor, cobranca.Vencimento,
                mensalidade.Contrato!.Partes.FirstOrDefault(p => p.Papel == PartePapel.Locatario)?.Pessoa?.Nome ?? "—"),
            via);
        cobranca.LinhaDigitavel = linha;
        cobranca.PixCopiaECola = pix;

        db.Cobrancas.Add(cobranca);
        await db.SaveChangesAsync();
        return cobranca;
    }

    public async Task<List<Cobranca>> ListarPorMensalidadeAsync(int mensalidadeId)
    {
        if (!await db.Mensalidades.AnyAsync(m => m.Id == mensalidadeId))
            throw new NotFoundException("Mensalidade não encontrada.");

        return await db.Cobrancas.AsNoTracking()
            .Where(c => c.MensalidadeId == mensalidadeId)
            .OrderByDescending(c => c.CriadoEm)
            .ToListAsync();
    }

    /// <summary>Vincula as cobranças à baixa (chamado pelo FinanceiroService).</summary>
    public static async Task MarcarComoPagasAsync(AppDbContext db, int mensalidadeId)
    {
        var cobrancas = await db.Cobrancas
            .Where(c => c.MensalidadeId == mensalidadeId && c.Status == CobrancaStatus.Emitida)
            .ToListAsync();
        foreach (var cobranca in cobrancas)
        {
            cobranca.Status = CobrancaStatus.Paga;
            cobranca.PagaEm = DateTime.UtcNow;
        }
    }

    /// <summary>Estorno da baixa devolve as cobranças ao estado emitida.</summary>
    public static async Task EstornarAsync(AppDbContext db, int mensalidadeId)
    {
        var cobrancas = await db.Cobrancas
            .Where(c => c.MensalidadeId == mensalidadeId && c.Status == CobrancaStatus.Paga)
            .ToListAsync();
        foreach (var cobranca in cobrancas)
        {
            cobranca.Status = CobrancaStatus.Emitida;
            cobranca.PagaEm = null;
        }
    }
}
