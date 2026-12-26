using ImobiManager.Api.Boletos;
using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Pdf;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Services;

/// <summary>Cobrança mensal: listagem, baixa, estorno e recibo (RF-FIN-01..04).</summary>
public class FinanceiroService(AppDbContext db, ReciboPdfGenerator reciboGenerator, ICurrentUser currentUser)
{
    private IQueryable<Mensalidade> BaseQuery => db.Mensalidades
        .AsNoTracking()
        .Include(m => m.Contrato!).ThenInclude(c => c.Imovel!).ThenInclude(i => i.Proprietario!)
        .Include(m => m.Contrato!).ThenInclude(c => c.Partes).ThenInclude(p => p.Pessoa!);

    public async Task<PagedResult<MensalidadeDto>> ListarAsync(
        MensalidadeStatus? status, DateOnly? competencia, DateOnly? vencimentoDe, DateOnly? vencimentoAte,
        int? contratoId, string? search, int? pagina, int? tamanho)
    {
        var (pag, tam) = Paging.Normalizar(pagina, tamanho);
        var query = BaseQuery.AsQueryable();

        if (status.HasValue) query = query.Where(m => m.Status == status.Value);
        if (competencia.HasValue)
        {
            var comp = new DateOnly(competencia.Value.Year, competencia.Value.Month, 1);
            query = query.Where(m => m.Competencia == comp);
        }
        if (vencimentoDe.HasValue) query = query.Where(m => m.Vencimento >= vencimentoDe.Value);
        if (vencimentoAte.HasValue) query = query.Where(m => m.Vencimento <= vencimentoAte.Value);
        if (contratoId.HasValue) query = query.Where(m => m.ContratoId == contratoId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var termo = search.Trim().ToLower();
            query = query.Where(m =>
                m.Contrato!.Numero.ToLower().Contains(termo) ||
                m.Contrato.Imovel!.Logradouro.ToLower().Contains(termo) ||
                m.Contrato.Partes.Any(p => p.Papel == PartePapel.Locatario &&
                    p.Pessoa!.Nome.ToLower().Contains(termo)));
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderBy(m => m.Vencimento)
            .Skip((pag - 1) * tam).Take(tam)
            .ToListAsync();

        return new PagedResult<MensalidadeDto>(items.Select(ToDto).ToList(), pag, tam, total);
    }

    public async Task<MensalidadeDto> ObterAsync(int id)
    {
        var m = await BaseQuery.FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException("Mensalidade não encontrada.");
        return ToDto(m);
    }

    /// <summary>RF-FIN-02: registra o pagamento (baixa).</summary>
    public async Task<MensalidadeDto> BaixarAsync(int id, BaixarMensalidadeDto dto)
    {
        if (!Enum.IsDefined(dto.FormaPagamento))
            throw new ValidationException("Forma de pagamento inválida.");
        var m = await db.Mensalidades
            .Include(x => x.Contrato!).ThenInclude(c => c.Imovel!).ThenInclude(i => i.Proprietario!)
            .Include(x => x.Contrato!).ThenInclude(c => c.Partes).ThenInclude(p => p.Pessoa!)
            .FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException("Mensalidade não encontrada.");

        if (m.Status is not (MensalidadeStatus.Pendente or MensalidadeStatus.Atrasado))
            throw new ConflictException("A mensalidade já foi baixada ou está cancelada.");

        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var dataPagamento = dto.DataPagamento ?? hoje;
        if (dataPagamento > hoje)
            throw new ValidationException("A data de pagamento não pode ser futura.");
        if (dataPagamento < m.Contrato!.DataInicio)
            throw new ValidationException("A data de pagamento não pode ser anterior ao início do contrato.");

        var amountPaid = FinancialCalculator.Round(dto.ValorPago ?? m.ValorTotal);
        if (amountPaid < m.ValorTotal)
            throw new ValidationException("A baixa exige quitação integral: o valor pago deve cobrir o total da mensalidade.");

        m.Status = MensalidadeStatus.Pago;
        m.DataPagamento = dataPagamento;
        m.ValorPago = amountPaid;
        m.FormaPagamento = dto.FormaPagamento;
        m.Observacao = string.IsNullOrWhiteSpace(dto.Observacao) ? null : dto.Observacao.Trim();
        m.BaixadoPorId = currentUser.Id;

        // B2 — cobranças emitidas para esta mensalidade acompanham a baixa.
        await CobrancaService.MarcarComoPagasAsync(db, id);

        await db.SaveChangesAsync();
        return ToDto(m);
    }

    /// <summary>RF-FIN-02: estorno restaura o status anterior ao pagamento.</summary>
    public async Task<MensalidadeDto> EstornarAsync(int id)
    {
        var m = await db.Mensalidades
            .Include(x => x.Contrato!).ThenInclude(c => c.Imovel!).ThenInclude(i => i.Proprietario!)
            .Include(x => x.Contrato!).ThenInclude(c => c.Partes).ThenInclude(p => p.Pessoa!)
            .FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException("Mensalidade não encontrada.");

        if (m.Status != MensalidadeStatus.Pago)
            throw new ConflictException("Apenas mensalidades pagas podem ser estornadas.");

        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var rescisao = m.Contrato!.DataEncerramentoEfetiva;
        var competenciaRescisao = rescisao.HasValue
            ? new DateOnly(rescisao.Value.Year, rescisao.Value.Month, 1)
            : (DateOnly?)null;
        var mensalidadeCancelada = competenciaRescisao.HasValue && m.Competencia > competenciaRescisao.Value;
        m.Status = mensalidadeCancelada
            ? MensalidadeStatus.Cancelada
            : m.Vencimento < hoje ? MensalidadeStatus.Atrasado : MensalidadeStatus.Pendente;
        m.DataPagamento = null;
        m.ValorPago = null;
        m.FormaPagamento = null;
        m.BaixadoPorId = null;
        var estorno = $"Estornado em {hoje:dd/MM/yyyy}.";
        if (string.IsNullOrWhiteSpace(m.Observacao))
            m.Observacao = estorno;
        else
        {
            var maxPrefixo = 500 - estorno.Length - 1; // matches Mensalidade.Observacao varchar(500)
            var prefixo = m.Observacao;
            if (prefixo.Length > maxPrefixo)
            {
                // Cut on a rune boundary: half a surrogate pair is invalid UTF-16 and Npgsql rejects the save.
                var corte = char.IsHighSurrogate(prefixo[maxPrefixo - 1]) ? maxPrefixo - 1 : maxPrefixo;
                prefixo = prefixo[..corte].TrimEnd();
            }
            m.Observacao = $"{prefixo} {estorno}";
        }

        // B2 — estorno devolve as cobranças ao estado emitida (ou cancela quando a mensalidade foi cancelada).
        await CobrancaService.EstornarAsync(db, id, mensalidadeCancelada);

        await db.SaveChangesAsync();
        return ToDto(m);
    }

    /// <summary>RF-FIN-03: recibo em PDF (somente após o pagamento).</summary>
    public byte[] GerarRecibo(int id)
    {
        var m = db.Mensalidades
            .Include(x => x.Contrato!).ThenInclude(c => c.Imovel!).ThenInclude(i => i.Proprietario!)
            .Include(x => x.Contrato!).ThenInclude(c => c.Partes).ThenInclude(p => p.Pessoa!)
            .AsNoTracking()
            .FirstOrDefault(x => x.Id == id)
            ?? throw new NotFoundException("Mensalidade não encontrada.");

        if (m.Status != MensalidadeStatus.Pago)
            throw new ConflictException("O recibo só fica disponível após a baixa do pagamento.");

        return reciboGenerator.Gerar(m);
    }

    /// <summary>RF-FIN-05 (parte 1): marca como atrasadas as pendentes vencidas (job diário).</summary>
    public async Task<int> MarcarAtrasadasAsync()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        return await db.Mensalidades
            .Where(m => m.Status == MensalidadeStatus.Pendente && m.Vencimento < hoje)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, MensalidadeStatus.Atrasado));
    }

    private static MensalidadeDto ToDto(Mensalidade m)
    {
        var c = m.Contrato!;
        var locatario = c.Partes
            .FirstOrDefault(p => p.Papel == PartePapel.Locatario)?.Pessoa?.Nome ?? "—";
        var composition = FinancialCalculator.Calculate(
            m.ValorAluguel, m.ValorCondominio, m.ValorIptu, m.ValorPago, c.TaxaAdministracaoPercentual);

        int? diasAtraso = null;
        decimal? multaMora = null;
        decimal? jurosMora = null;
        if (m.Status == MensalidadeStatus.Atrasado)
        {
            var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
            var (_, multa, juros) = Mora.Calcular(m.Vencimento, m.ValorTotal, hoje);
            diasAtraso = Mora.DiasAtraso(m.Vencimento, hoje);
            multaMora = multa;
            jurosMora = juros;
        }

        return new MensalidadeDto(
            m.Id, c.Id, c.Numero, c.ImovelId,
            $"{c.Imovel!.Logradouro}, {c.Imovel.Numero}",
            locatario,
            c.Imovel.Proprietario!.Nome,
            m.Competencia, m.Vencimento,
            m.ValorAluguel, m.ValorCondominio, m.ValorIptu, m.ValorTotal, m.Sequencia,
            m.Status, m.DataPagamento, m.ValorPago, m.FormaPagamento, m.Observacao,
            composition.NetPayout,
            diasAtraso, multaMora, jurosMora);
    }
}
