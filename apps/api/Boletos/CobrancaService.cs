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
        var digitos = new string(Digitos(dados, "boleto", 47).Select(d => (char)('0' + d)).ToArray());
        return $"{digitos[..5]}.{digitos[5..10]} {digitos[10..15]}.{digitos[15..21]} " +
               $"{digitos[21..26]}.{digitos[26..32]} {digitos[32..47]}";
    }

    /// <summary>Código PIX copia-e-cola plausível (prefixo EMV real "000201") com sufixo simulado.</summary>
    internal static string PixCopiaECola(CobrancaDados dados)
    {
        var corpo = new string(Digitos(dados, "pix", 66).Select(d => (char)('0' + d)).ToArray());
        var valor = dados.Valor.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        return $"00020126SIMULADA-NAO-PAGAVEL{valor.PadLeft(9, '0')}6304{corpo}";
    }

    private static IEnumerable<int> Digitos(CobrancaDados dados, string tag, int quantidade)
    {
        var baseKey = $"{tag}:{dados.CobrancaId}:{dados.Valor.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}:{dados.Vencimento:yyyy-MM-dd}:{dados.PagadorNome}";
        var bytes = new List<byte>();
        for (var bloco = 0; bytes.Count < quantidade; bloco++)
            bytes.AddRange(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes($"{baseKey}:{bloco}")));
        return bytes.Take(quantidade).Select(b => b % 10);
    }
}

/// <summary>Serviço de emissão e histórico de cobranças por mensalidade (B2).</summary>
public class CobrancaService(AppDbContext db, IOptions<BoletoOptions> opts, ICurrentUser currentUser, TimeProvider clock)
{
    public async Task<Cobranca> EmitirAsync(int mensalidadeId, CobrancaVia via)
    {
        var mensalidade = await db.Mensalidades
            .Include(m => m.Contrato!).ThenInclude(c => c.Partes).ThenInclude(p => p.Pessoa!)
            .FirstOrDefaultAsync(m => m.Id == mensalidadeId)
            ?? throw new NotFoundException("Mensalidade não encontrada.");

        if (mensalidade.Status is not (MensalidadeStatus.Pendente or MensalidadeStatus.Atrasado))
            throw new ConflictException("Cobrança só pode ser emitida para mensalidade pendente ou atrasada.");
        if (!Enum.IsDefined(via))
            throw new ValidationException("Via de cobrança inválida.");

        var opcoes = opts.Value;
        IBoletoGateway gateway = opcoes.Provedor.Equals("Simulado", StringComparison.OrdinalIgnoreCase)
            ? new GatewaySimulado()
            : throw new AppException(501,
                $"Provedor de cobrança '{opcoes.Provedor}' ainda não integrado — a ativação aguarda credenciais/configuração.");

        var simulada = !opcoes.Ativo || gateway is GatewaySimulado;
        var valor = mensalidade.ValorTotal;
        if (mensalidade.Status == MensalidadeStatus.Atrasado)
        {
            var (_, multa, juros) = Mora.Calcular(mensalidade.Vencimento, mensalidade.ValorTotal,
                DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
            valor += multa + juros;
        }

        // Re-emission cancels still-open charges for the same installment.
        var anteriores = await db.Cobrancas
            .Where(c => c.MensalidadeId == mensalidadeId && c.Status == CobrancaStatus.Emitida)
            .ToListAsync();
        foreach (var anterior in anteriores)
            anterior.Status = CobrancaStatus.Cancelada;

        var cobranca = new Cobranca
        {
            MensalidadeId = mensalidadeId,
            Via = via,
            Status = CobrancaStatus.Emitida,
            Vencimento = mensalidade.Vencimento,
            Valor = valor,
            Provedor = gateway.Provedor,
            Simulada = simulada,
            Observacao = simulada
                ? "Cobrança SIMULADA (gateway inativo) — configure Boletos:Ativo e o provedor para emissão real."
                : null,
            EmitidaPorId = currentUser.Id,
        };

        // Persist before emitting so the gateway receives the real ID (distinct numbers per charge).
        db.Cobrancas.Add(cobranca);
        await db.SaveChangesAsync();

        try
        {
            var (linha, pix) = await gateway.EmitirAsync(
                new CobrancaDados(cobranca.Id, cobranca.Valor, cobranca.Vencimento,
                    mensalidade.Contrato!.Partes.FirstOrDefault(p => p.Papel == PartePapel.Locatario)?.Pessoa?.Nome ?? "—"),
                via);
            cobranca.LinhaDigitavel = linha;
            cobranca.PixCopiaECola = pix;
            await db.SaveChangesAsync();
            return cobranca;
        }
        catch
        {
            db.Cobrancas.Remove(cobranca);
            foreach (var anterior in anteriores)
                anterior.Status = CobrancaStatus.Emitida;
            await db.SaveChangesAsync();
            throw;
        }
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
            .OrderByDescending(c => c.CriadoEm).ThenByDescending(c => c.Id)
            .ToListAsync();
        if (cobrancas.Count == 0) return;

        cobrancas[0].Status = CobrancaStatus.Paga;
        cobrancas[0].PagaEm = DateTime.UtcNow;
        foreach (var duplicada in cobrancas.Skip(1))
            duplicada.Status = CobrancaStatus.Cancelada;
    }

    /// <summary>Reversing settlement reopens the paid charge, or cancels it when the installment was cancelled.</summary>
    public static async Task EstornarAsync(AppDbContext db, int mensalidadeId, bool cancelar = false)
    {
        var cobrancas = await db.Cobrancas
            .Where(c => c.MensalidadeId == mensalidadeId && c.Status == CobrancaStatus.Paga)
            .OrderByDescending(c => c.PagaEm).ThenByDescending(c => c.Id)
            .ToListAsync();
        if (cobrancas.Count == 0) return;

        cobrancas[0].Status = cancelar ? CobrancaStatus.Cancelada : CobrancaStatus.Emitida;
        cobrancas[0].PagaEm = null;
        foreach (var duplicada in cobrancas.Skip(1))
        {
            duplicada.Status = CobrancaStatus.Cancelada;
            duplicada.PagaEm = null;
        }
    }
}
