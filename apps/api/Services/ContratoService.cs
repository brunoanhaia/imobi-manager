using System.Text;
using ImobiManager.Api.Common;
using ImobiManager.Api.Data;
using ImobiManager.Api.Domain;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Pdf;
using Microsoft.EntityFrameworkCore;

namespace ImobiManager.Api.Services;

/// <summary>
/// Regras de negócio de contratos de locação (RF-CONT-01..09).
/// A criação é bloqueada por pendências documentais (RF-CONT-02).
/// </summary>
public class ContratoService(
    AppDbContext db,
    DocumentoService documentoService,
    ContratoPdfGenerator pdfGenerator,
    ICurrentUser currentUser)
{
    // ------------------------------------------------------------------ listagem

    public async Task<PagedResult<ContratoResumoDto>> ListarAsync(
        ContratoStatus? status, string? search, int? pagina, int? tamanho)
    {
        var (pag, tam) = Paging.Normalizar(pagina, tamanho);
        var query = db.Contratos.AsNoTracking().AsQueryable();

        if (status.HasValue) query = query.Where(c => c.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var termo = search.Trim().ToLower();
            query = query.Where(c =>
                c.Numero.ToLower().Contains(termo)
                || c.Imovel!.Codigo.ToLower().Contains(termo)
                || c.Imovel!.Logradouro.ToLower().Contains(termo)
                || c.Partes.Any(p => p.Papel == PartePapel.Locatario &&
                    p.Pessoa!.Nome.ToLower().Contains(termo)));
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(c => c.CriadoEm)
            .Skip((pag - 1) * tam).Take(tam)
            .Select(c => new ContratoResumoDto(
                c.Id,
                c.Numero,
                c.Status,
                c.Imovel!.Codigo,
                c.Imovel.Logradouro + ", " + c.Imovel.Numero,
                c.Partes.Where(p => p.Papel == PartePapel.Locatario)
                    .Select(p => p.Pessoa!.Nome).FirstOrDefault() ?? "—",
                c.DataInicio,
                c.DataFim,
                c.ValorAluguel,
                c.ValorAluguel + c.ValorCondominio + c.ValorIptu,
                c.Mensalidades.Count(m =>
                    m.Status == MensalidadeStatus.Pendente || m.Status == MensalidadeStatus.Atrasado)))
            .ToListAsync();

        return new PagedResult<ContratoResumoDto>(items, pag, tam, total);
    }

    public async Task<ContratoDto> ObterAsync(int id)
    {
        var c = await QueryCompleta().FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException("Contrato não encontrado.");
        return ToDto(c);
    }

    // ------------------------------------------------------------------ criação

    public async Task<ContratoDto> CriarAsync(CreateContratoDto dto)
    {
        // RF-CONT-01: imóvel disponível
        var imovel = await db.Imoveis
            .Include(i => i.Proprietario)
            .FirstOrDefaultAsync(i => i.Id == dto.ImovelId)
            ?? throw new NotFoundException("Imóvel não encontrado.");
        if (imovel.Status != StatusImovel.Disponivel)
            throw new ConflictException("O imóvel não está disponível para locação.");
        if (imovel.Finalidade == FinalidadeImovel.Venda)
            throw new ConflictException("O imóvel está disponível apenas para venda — contratos de locação exigem finalidade Locação ou Ambas.");

        // RF-CONT-01: datas e condições
        if (dto.DataFim <= dto.DataInicio)
            throw new ValidationException("A data final deve ser posterior à data de início.");
        if (dto.DataFim < AddMonthsClamped(dto.DataInicio, 1))
            throw new ValidationException("O prazo mínimo do contrato é de 1 mês.");
        if (dto.DataFim > AddMonthsClamped(dto.DataInicio, 240))
            throw new ValidationException("O prazo máximo do contrato é de 240 meses.");
        if (!Enum.IsDefined(dto.Garantia) || !Enum.IsDefined(dto.IndiceReajuste)
            || dto.Partes.Any(p => !Enum.IsDefined(p.Papel)))
            throw new ValidationException("Garantia, índice ou papel de parte inválido.");
        if (dto.DiaVencimento is < 1 or > 28)
            throw new ValidationException("O dia de vencimento deve estar entre 1 e 28.");
        if (dto.ValorAluguel <= 0)
            throw new ValidationException("O valor do aluguel deve ser maior que zero.");
        if (dto.ValorCondominio < 0 || dto.ValorIptu < 0 || dto.ValorCaucao < 0)
            throw new ValidationException("Valores monetários não podem ser negativos.");
        if (dto.TaxaAdministracaoPercentual is < 0 or > 100)
            throw new ValidationException("A taxa de administração deve estar entre 0 e 100%.");
        if (dto.MultaRescisoriaAluguais is < 0 or > 12)
            throw new ValidationException("A multa rescisória deve estar entre 0 e 12 aluguéis.");
        if (dto.IndiceReajuste == IndiceReajuste.PercentualFixo && (dto.PercentualReajusteFixo is null or <= 0))
            throw new ValidationException("Informe o percentual fixo de reajuste.");

        // RF-CONT-01/03: partes e garantia
        if (dto.Partes.Count == 0 || dto.Partes.All(p => p.Papel != PartePapel.Locatario))
            throw new ValidationException("Informe ao menos um locatário.");
        if (dto.Partes.GroupBy(p => p.PessoaId).Any(g => g.Count() > 1))
            throw new ValidationException("Uma pessoa não pode figurar duas vezes no mesmo contrato.");
        if (dto.Garantia == GarantiaTipo.Fiador && dto.Partes.All(p => p.Papel != PartePapel.Fiador))
            throw new ValidationException("A garantia por fiador exige ao menos um fiador entre as partes.");
        if (dto.Garantia == GarantiaTipo.Caucao && (dto.ValorCaucao is null or <= 0))
            throw new ValidationException("Informe o valor da caução para esta garantia.");
        if (dto.Garantia == GarantiaTipo.SeguroFianca && string.IsNullOrWhiteSpace(dto.SeguroFiancaNome))
            throw new ValidationException("Informe a seguradora do seguro-fiança.");

        var pessoasIds = dto.Partes.Select(p => p.PessoaId).Distinct().ToList();
        var pessoas = await db.Pessoas.Where(p => pessoasIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        foreach (var parte in dto.Partes)
        {
            if (!pessoas.TryGetValue(parte.PessoaId, out var pessoa) || !pessoa.Ativo)
                throw new ValidationException($"A pessoa informada (id {parte.PessoaId}) não existe ou está desativada.");
        }

        // RF-CONT-02: bloqueio por pendências documentais
        var pendencias = await documentoService.PendenciasParaContratoAsync(
            dto.Partes.Select(p => (p.PessoaId, p.Papel)), dto.DataInicio);
        if (pendencias.Count > 0)
        {
            throw new ValidationException(
                "Há pendências documentais que bloqueiam a geração deste contrato.",
                new Dictionary<string, object?> { ["pendencias"] = pendencias });
        }

        // Sincroniza o papel contratual no cadastro da pessoa.
        foreach (var parte in dto.Partes)
        {
            var papelFlag = parte.Papel == PartePapel.Locatario ? PapelPessoa.Locatario : PapelPessoa.Fiador;
            if ((pessoas[parte.PessoaId].Papeis & papelFlag) == 0)
                pessoas[parte.PessoaId].Papeis |= papelFlag;
        }

        var clausulasBiblioteca = dto.ClausulaIds.Count == 0
            ? new List<Clausula>()
            : await db.Clausulas
                .Where(c => c.Ativa && dto.ClausulaIds.Contains(c.Id))
                .OrderBy(c => c.Ordem).ThenBy(c => c.Id)
                .ToListAsync();

        var contrato = new Contrato
        {
            Numero = await ProximoNumeroAsync(),
            ImovelId = imovel.Id,
            DataInicio = dto.DataInicio,
            DataFim = dto.DataFim,
            DiaVencimento = dto.DiaVencimento,
            ValorAluguel = dto.ValorAluguel,
            ValorCondominio = dto.ValorCondominio ?? imovel.ValorCondominio,
            ValorIptu = dto.ValorIptu ?? imovel.ValorIptu,
            TaxaAdministracaoPercentual = dto.TaxaAdministracaoPercentual,
            Garantia = dto.Garantia,
            ValorCaucao = dto.Garantia == GarantiaTipo.Caucao ? dto.ValorCaucao : null,
            SeguroFiancaNome = dto.Garantia == GarantiaTipo.SeguroFianca ? dto.SeguroFiancaNome?.Trim() : null,
            IndiceReajuste = dto.IndiceReajuste,
            PercentualReajusteFixo = dto.IndiceReajuste == IndiceReajuste.PercentualFixo ? dto.PercentualReajusteFixo : null,
            MultaRescisoriaAluguais = dto.MultaRescisoriaAluguais,
            Observacoes = string.IsNullOrWhiteSpace(dto.Observacoes) ? null : dto.Observacoes.Trim(),
            ClausulasTexto = ComporClausulas(dto, imovel, clausulasBiblioteca),
            Status = ContratoStatus.Ativo,
            Partes = dto.Partes.Select(p => new ContratoParte { PessoaId = p.PessoaId, Papel = p.Papel }).ToList()
        };

        // RF-CONT-06: mensalidades de toda a vigência
        contrato.Mensalidades = GerarMensalidades(contrato);
        imovel.Status = StatusImovel.Locado; // RF-IMO-04

        db.Contratos.Add(contrato);
        await db.SaveChangesAsync();
        return await ObterAsync(contrato.Id);
    }

    /// <summary>
    /// RF-CONT-07: penalty proportional to remaining contract time
    /// (Lei 8.245/91, art. 4º): rent × penalty rents × remaining days ÷ total days.
    /// Natural termination (effective date ≥ end) → 0.
    /// </summary>
    internal static decimal CalcularMultaRescisoria(Contrato contrato, DateOnly dataEfetiva)
    {
        if (dataEfetiva >= contrato.DataFim) return 0;

        var diasTotais = contrato.DataFim.DayNumber - contrato.DataInicio.DayNumber;
        var diasRestantes = contrato.DataFim.DayNumber - dataEfetiva.DayNumber;
        if (diasTotais <= 0 || diasRestantes <= 0) return 0;

        var multaCheia = contrato.ValorAluguel * contrato.MultaRescisoriaAluguais;
        return Math.Round(multaCheia * diasRestantes / diasTotais, 2, MidpointRounding.AwayFromZero);
    }

    // ------------------------------------------------------------------ ciclo de vida

    /// <summary>RF-CONT-07: encerramento (natural) ou rescisão (com multa limitada).</summary>
    public async Task<EncerrarContratoResultDto> EncerrarAsync(int id, EncerrarContratoDto dto)
    {
        var contrato = await db.Contratos
            .Include(c => c.Mensalidades)
            .Include(c => c.Imovel)
            .FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new NotFoundException("Contrato não encontrado.");
        if (contrato.Status != ContratoStatus.Ativo)
            throw new ConflictException("O contrato não está ativo.");

        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        if (dto.DataEfetiva < contrato.DataInicio)
            throw new ValidationException("A data efetiva não pode ser anterior ao início do contrato.");
        if (dto.DataEfetiva > hoje)
            throw new ValidationException("A data efetiva não pode ser futura.");

        var rescisao = dto.DataEfetiva < contrato.DataFim;
        var multa = CalcularMultaRescisoria(contrato, dto.DataEfetiva);

        var competenciaEfetiva = new DateOnly(dto.DataEfetiva.Year, dto.DataEfetiva.Month, 1);
        var canceladas = 0;
        var canceladasIds = new List<int>();
        foreach (var m in contrato.Mensalidades)
        {
            if ((m.Status == MensalidadeStatus.Pendente || m.Status == MensalidadeStatus.Atrasado)
                && m.Competencia > competenciaEfetiva)
            {
                m.Status = MensalidadeStatus.Cancelada;
                canceladas++;
                canceladasIds.Add(m.Id);
            }
        }

        if (canceladasIds.Count > 0)
            await CancelarCobrancasEmitidasAsync(canceladasIds);

        contrato.Status = rescisao ? ContratoStatus.Rescindido : ContratoStatus.Encerrado;
        contrato.EncerradoEm = DateTime.UtcNow;
        contrato.DataEncerramentoEfetiva = dto.DataEfetiva;
        contrato.MultaCobrada = multa;
        contrato.MotivoEncerramento = string.IsNullOrWhiteSpace(dto.Motivo) ? null : dto.Motivo.Trim();
        if (contrato.Imovel is not null)
            contrato.Imovel.Status = StatusImovel.Disponivel; // RF-IMO-04

        await db.SaveChangesAsync();
        return new EncerrarContratoResultDto(contrato.Status, multa, canceladas);
    }

    /// <summary>RF-CONT-08: renovação estende a vigência e gera as novas mensalidades.</summary>
    public async Task<ContratoDto> RenovarAsync(int id, RenovarContratoDto dto)
    {
        var contrato = await db.Contratos
            .Include(c => c.Mensalidades)
            .FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new NotFoundException("Contrato não encontrado.");
        if (contrato.Status != ContratoStatus.Ativo)
            throw new ConflictException("Apenas contratos ativos podem ser renovados.");
        if (dto.NovaDataFim <= contrato.DataFim)
            throw new ValidationException("A nova data final deve ser posterior à vigência atual.");
        if (dto.NovaDataFim > AddMonthsClamped(contrato.DataInicio, 240))
            throw new ValidationException("O prazo máximo do contrato é de 240 meses.");
        if (dto.NovoValorAluguel is <= 0)
            throw new ValidationException("O novo valor do aluguel deve ser maior que zero.");

        var dataFimAnterior = contrato.DataFim;
        var valorAnterior = contrato.ValorAluguel;
        var novoValor = dto.NovoValorAluguel ?? valorAnterior;
        var inicioRenovacao = dataFimAnterior.AddDays(1);
        var seq = contrato.Mensalidades.Count == 0 ? 0 : contrato.Mensalidades.Max(m => m.Sequencia);
        var ultimaCompetencia = new DateOnly(dto.NovaDataFim.Year, dto.NovaDataFim.Month, 1);
        var existentesIds = new List<int>();

        for (var comp = new DateOnly(inicioRenovacao.Year, inicioRenovacao.Month, 1);
             comp <= ultimaCompetencia; comp = comp.AddMonths(1))
        {
            var diasNoMes = DateTime.DaysInMonth(comp.Year, comp.Month);
            var primeiroDia = new DateOnly(comp.Year, comp.Month, 1);
            var ultimoDia = new DateOnly(comp.Year, comp.Month, diasNoMes);
            var de = inicioRenovacao > primeiroDia ? inicioRenovacao : primeiroDia;
            var ate = dto.NovaDataFim < ultimoDia ? dto.NovaDataFim : ultimoDia;
            var dias = ate.DayNumber - de.DayNumber + 1;
            var cheio = dias == diasNoMes;

            var aluguel = cheio ? novoValor : Proporcional(novoValor, dias, diasNoMes);
            var condominio = cheio ? contrato.ValorCondominio : Proporcional(contrato.ValorCondominio, dias, diasNoMes);
            var iptu = cheio ? contrato.ValorIptu : Proporcional(contrato.ValorIptu, dias, diasNoMes);

            var existente = contrato.Mensalidades.FirstOrDefault(m => m.Competencia == comp);
            if (existente is not null)
            {
                if (existente.Status is not (MensalidadeStatus.Pendente or MensalidadeStatus.Atrasado))
                    throw new ConflictException(
                        $"A mensalidade de {comp:MM/yyyy} já foi baixada; não é possível incorporar os dias restantes da renovação.");
                existente.ValorAluguel += aluguel;
                existente.ValorCondominio += condominio;
                existente.ValorIptu += iptu;
                existentesIds.Add(existente.Id);
                continue;
            }

            var dia = Math.Min(contrato.DiaVencimento, diasNoMes);
            var vencimento = new DateOnly(comp.Year, comp.Month, dia);
            if (comp == ultimaCompetencia && dto.NovaDataFim.Day < diasNoMes && vencimento > dto.NovaDataFim)
                vencimento = dto.NovaDataFim;

            contrato.Mensalidades.Add(new Mensalidade
            {
                Competencia = comp,
                Vencimento = vencimento,
                ValorAluguel = aluguel,
                ValorCondominio = condominio,
                ValorIptu = iptu,
                Sequencia = ++seq,
                Status = MensalidadeStatus.Pendente
            });
        }

        await CancelarCobrancasEmitidasAsync(existentesIds);

        if (novoValor != valorAnterior)
        {
            contrato.ValorAluguel = novoValor;
            db.Reajustes.Add(new Reajuste
            {
                ContratoId = id,
                Competencia = new DateOnly(inicioRenovacao.Year, inicioRenovacao.Month, 1),
                Indice = contrato.IndiceReajuste,
                Percentual = Math.Round((novoValor / valorAnterior - 1m) * 100m, 2, MidpointRounding.AwayFromZero),
                ValorAnterior = valorAnterior,
                ValorNovo = novoValor,
                AplicadoPorId = currentUser.Id
            });
        }

        contrato.DataFim = dto.NovaDataFim;
        await db.SaveChangesAsync();
        return await ObterAsync(id);
    }

    /// <summary>RF-CONT-09: reajuste com histórico auditável.</summary>
    public async Task<ReajusteResultadoDto> ReajustarAsync(int id, ReajustarContratoDto dto)
    {
        var contrato = await db.Contratos
            .Include(c => c.Mensalidades)
            .Include(c => c.Reajustes)
            .FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new NotFoundException("Contrato não encontrado.");
        if (contrato.Status != ContratoStatus.Ativo)
            throw new ConflictException("Apenas contratos ativos podem ser reajustados.");
        if (dto.Percentual is < 0.01m or > 50m || Math.Round(dto.Percentual, 2) != dto.Percentual)
            throw new ValidationException("O percentual de reajuste deve estar entre 0,01% e 50%, com até 2 casas decimais.");

        var competencia = new DateOnly(dto.Competencia.Year, dto.Competencia.Month, 1);
        var inicio = new DateOnly(contrato.DataInicio.Year, contrato.DataInicio.Month, 1);
        var fim = new DateOnly(contrato.DataFim.Year, contrato.DataFim.Month, 1);
        if (competencia <= inicio)
            throw new ValidationException("A competência do reajuste deve ser posterior ao início do contrato.");
        if (competencia > fim)
            throw new ValidationException("A competência do reajuste deve estar dentro da vigência.");
        if (MesesEntre(inicio, competencia) < 12)
            throw new ValidationException("O reajuste respeita a periodicidade mínima de 12 meses (Lei 10.192/2001).");
        var ultimoReajuste = contrato.Reajustes.OrderByDescending(r => r.Competencia).FirstOrDefault();
        if (ultimoReajuste is not null && MesesEntre(ultimoReajuste.Competencia, competencia) < 12)
            throw new ValidationException("O reajuste respeita a periodicidade mínima de 12 meses (Lei 10.192/2001).");
        if (contrato.Reajustes.Any(r => r.Competencia >= competencia))
            throw new ConflictException("Já existe reajuste aplicado a partir desta competência.");
        if (contrato.Mensalidades.Any(m => m.Competencia == competencia &&
            m.Status is not (MensalidadeStatus.Pendente or MensalidadeStatus.Atrasado)))
            throw new ConflictException("A mensalidade da competência já foi baixada; reajuste a partir da próxima.");

        var anterior = contrato.ValorAluguel;
        var novoValor = Math.Round(anterior * (1 + dto.Percentual / 100m), 2, MidpointRounding.AwayFromZero);
        contrato.ValorAluguel = novoValor;

        var atualizadas = 0;
        var atualizadasIds = new List<int>();
        foreach (var m in contrato.Mensalidades.Where(m =>
            m.Competencia >= competencia &&
            (m.Status == MensalidadeStatus.Pendente || m.Status == MensalidadeStatus.Atrasado)))
        {
            // Preserve the pro-rata for partial competences (start/end mid-month).
            m.ValorAluguel = Math.Round(m.ValorAluguel * novoValor / anterior, 2, MidpointRounding.AwayFromZero);
            atualizadas++;
            atualizadasIds.Add(m.Id);
        }

        if (atualizadasIds.Count > 0)
            await CancelarCobrancasEmitidasAsync(atualizadasIds);

        db.Reajustes.Add(new Reajuste
        {
            ContratoId = id,
            Competencia = competencia,
            Indice = contrato.IndiceReajuste,
            Percentual = dto.Percentual,
            ValorAnterior = anterior,
            ValorNovo = novoValor,
            AplicadoPorId = currentUser.Id
        });

        await db.SaveChangesAsync();
        return new ReajusteResultadoDto(anterior, novoValor, atualizadas);
    }

    private async Task CancelarCobrancasEmitidasAsync(List<int> mensalidadeIds)
    {
        if (mensalidadeIds.Count == 0) return;
        var cobrancas = await db.Cobrancas
            .Where(c => mensalidadeIds.Contains(c.MensalidadeId) && c.Status == CobrancaStatus.Emitida)
            .ToListAsync();
        foreach (var c in cobrancas)
            c.Status = CobrancaStatus.Cancelada;
    }

    /// <summary>RF-CONT-05: PDF do contrato (QuestPDF).</summary>
    public byte[] GerarPdf(int id)
    {
        var contrato = QueryCompleta()
            .FirstOrDefault(c => c.Id == id)
            ?? throw new NotFoundException("Contrato não encontrado.");
        return pdfGenerator.Gerar(contrato);
    }

    // ------------------------------------------------------------------ jobs

    /// <summary>RF-FIN-05 (parte 2): encerra contratos com vigência esgotada.</summary>
    public async Task<int> EncerrarContratosExpiradosAsync()
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var expirados = await db.Contratos
            .Include(c => c.Imovel)
            .Where(c => c.Status == ContratoStatus.Ativo && c.DataFim < hoje)
            .ToListAsync();

        foreach (var contrato in expirados)
        {
            contrato.Status = ContratoStatus.Encerrado;
            contrato.EncerradoEm = DateTime.UtcNow;
            contrato.DataEncerramentoEfetiva = contrato.DataFim;
            if (contrato.Imovel is not null)
                contrato.Imovel.Status = StatusImovel.Disponivel;
        }

        await db.SaveChangesAsync();
        return expirados.Count;
    }

    // ------------------------------------------------------------------ apoio

    private IQueryable<Contrato> QueryCompleta() => db.Contratos
        .AsNoTracking()
        .Include(c => c.Imovel!).ThenInclude(i => i.Proprietario!)
        .Include(c => c.Partes).ThenInclude(p => p.Pessoa!)
        .Include(c => c.Reajustes)
        .Include(c => c.Mensalidades);

    private async Task<string> ProximoNumeroAsync()
    {
        var ano = DateTime.UtcNow.Year;
        var totalNoAno = await db.Contratos.CountAsync(c => c.CriadoEm.Year == ano);
        return $"CT-{ano}-{totalNoAno + 1:D4}";
    }

    /// <summary>
    /// RF-CONT-06: mensalidades de toda a vigência, com prorata die —
    /// a soma das cobranças é exatamente o prazo contratado × aluguel:
    ///   • início no meio do mês → 1ª parcela proporcional (dias de uso ÷ dias do mês);
    ///   • fim no meio do mês → última parcela proporcional (dias até o fim ÷ dias do mês);
    ///   • meses intermediários cheios.
    /// </summary>
    internal static List<Mensalidade> GerarMensalidades(Contrato contrato)
    {
        var mensalidades = new List<Mensalidade>();
        var primeiraCompetencia = new DateOnly(contrato.DataInicio.Year, contrato.DataInicio.Month, 1);
        var ultimaCompetencia = new DateOnly(contrato.DataFim.Year, contrato.DataFim.Month, 1);
        var seq = 1;

        for (var comp = primeiraCompetencia; comp <= ultimaCompetencia; comp = comp.AddMonths(1))
        {
            var diasNoMes = DateTime.DaysInMonth(comp.Year, comp.Month);
            var primeiroDia = new DateOnly(comp.Year, comp.Month, 1);
            var ultimoDia = new DateOnly(comp.Year, comp.Month, diasNoMes);
            var de = contrato.DataInicio > primeiroDia ? contrato.DataInicio : primeiroDia;
            var ate = contrato.DataFim < ultimoDia ? contrato.DataFim : ultimoDia;
            var dias = ate.DayNumber - de.DayNumber + 1;
            var cheio = dias == diasNoMes;

            var dia = Math.Min(contrato.DiaVencimento, diasNoMes);
            var vencimento = new DateOnly(comp.Year, comp.Month, dia);
            // Start after the due day: the first charge is due on the usage start date
            // (never on the same day as the second installment, which is due next month).
            if (comp == primeiraCompetencia && vencimento < contrato.DataInicio)
                vencimento = contrato.DataInicio;
            if (comp == ultimaCompetencia && contrato.DataFim.Day < diasNoMes && vencimento > contrato.DataFim)
                vencimento = contrato.DataFim;

            mensalidades.Add(new Mensalidade
            {
                Competencia = comp,
                Vencimento = vencimento,
                ValorAluguel = cheio ? contrato.ValorAluguel : Proporcional(contrato.ValorAluguel, dias, diasNoMes),
                ValorCondominio = cheio ? contrato.ValorCondominio : Proporcional(contrato.ValorCondominio, dias, diasNoMes),
                ValorIptu = cheio ? contrato.ValorIptu : Proporcional(contrato.ValorIptu, dias, diasNoMes),
                Sequencia = seq++,
                Status = MensalidadeStatus.Pendente
            });
        }

        return mensalidades;
    }

    private static decimal Proporcional(decimal valor, int dias, int diasNoMes) =>
        Math.Round(valor * dias / diasNoMes, 2, MidpointRounding.AwayFromZero);

    private static int MesesEntre(DateOnly inicio, DateOnly fim) =>
        ((fim.Year - inicio.Year) * 12) + (fim.Month - inicio.Month);

    /// <summary>RF-CONT-05: composição do texto consolidado de cláusulas (formato "## nª — TÍTULO").</summary>
    internal static string ComporClausulas(CreateContratoDto dto, Imovel imovel, IReadOnlyList<Clausula> biblioteca)
    {
        var sb = new StringBuilder();
        var n = 1;
        void Secao(string titulo, string texto)
        {
            sb.Append("## ").Append(n++).Append("ª — ").Append(titulo).Append('\n')
              .Append(texto.Trim()).Append("\n\n");
        }

        var condominio = dto.ValorCondominio ?? imovel.ValorCondominio;
        var iptu = dto.ValorIptu ?? imovel.ValorIptu;

        Secao("DO OBJETO",
            $"O presente contrato tem como OBJETO a locação do imóvel (código interno {imovel.Codigo}) situado em " +
            $"{imovel.Logradouro}, {imovel.Numero}" +
            (string.IsNullOrWhiteSpace(imovel.Complemento) ? "" : $", {imovel.Complemento}") +
            $", bairro {imovel.Bairro}, {imovel.Cidade}/{imovel.Uf}, CEP {imovel.Cep}" +
            (string.IsNullOrWhiteSpace(imovel.CondominioNome) ? "" : $" ({imovel.CondominioNome})") +
            ", destinado ao uso declarado pelo LOCATÁRIO, que aceita o imóvel nas condições em que se encontra, " +
            "declarando conhecer a legislação de regência (Lei nº 8.245/91).");

        Secao("DO VALOR E DO PAGAMENTO",
            $"O aluguel mensal é de {Formato.Brl(dto.ValorAluguel)}, vencível todo dia {dto.DiaVencimento}, " +
            "pagável em dinheiro, PIX, transferência ou boleto, mediante recibo. O não pagamento no vencimento " +
            "sujeita o LOCATÁRIO à multa moratória de 10% (dez por cento) sobre o valor devido, acrescida de juros " +
            "de mora de 1% (um por cento) ao mês, pro rata die, sem prejuízo do disposto no art. 9º, § 2º, da Lei nº 8.245/91.");

        if (condominio > 0 || iptu > 0)
        {
            var partes = new List<string>();
            if (condominio > 0) partes.Add($"taxa de condomínio de {Formato.Brl(condominio)}");
            if (iptu > 0) partes.Add($"IPTU de {Formato.Brl(iptu)}");
            Secao("DOS ENCARGOS",
                "Além do aluguel, o LOCATÁRIO pagará mensalmente, juntamente com o aluguel, a " +
                string.Join(" e a ", partes) +
                ". Os demais encargos decorrentes do uso do imóvel (água, luz, gás e consumos de sua responsabilidade) " +
                "correm por conta exclusiva do LOCATÁRIO.");
        }

        var reajuste = dto.IndiceReajuste switch
        {
            IndiceReajuste.IGPM => "anual, pela variação acumulada do IGP-M (FGV)",
            IndiceReajuste.IPCA => "anual, pela variação acumulada do IPC-A (IBGE)",
            IndiceReajuste.PercentualFixo => $"anual, de {Formato.Percentual(dto.PercentualReajusteFixo ?? 0m)} (percentual fixo)",
            _ => "anual, conforme índice pactuado"
        };
        Secao("DO REAJUSTE",
            $"O aluguel será reajustado {reajuste}, contado da data-base, independentemente de notificação, " +
            "incidindo sobre o valor vigente, sem prejuízo dos demais encargos.");

        var garantia = dto.Garantia switch
        {
            GarantiaTipo.Fiador =>
                "Fiador(es) do presente contrato, que assina(m) o termo de garantia anexo, obrigando-se " +
                "como principal pagador e solidário responsável por todas as obrigações assumidas pelo LOCATÁRIO, " +
                "inclusive aluguéis, encargos, multas e eventuais danos ao imóvel, até a efetiva desocupação e " +
                "entrega das chaves.",
            GarantiaTipo.Caucao =>
                $"Depósito caução de {Formato.Brl(dto.ValorCaucao ?? 0)}, conforme art. 38 da Lei nº 8.245/91, " +
                "que será devolvido ao final da locação, deduzidos eventuais débitos do LOCATÁRIO.",
            GarantiaTipo.SeguroFianca =>
                $"Seguro-fiança contratado junto à seguradora {dto.SeguroFiancaNome?.Trim()}, conforme art. 37 " +
                "da Lei nº 8.245/91, permanecendo o LOCATÁRIO obrigado a manter a apólice vigente durante toda a locação.",
            _ => "As partes optam pela locação sem garantia, nos termos do art. 37, parágrafo único, da Lei nº 8.245/91."
        };
        Secao("DA GARANTIA", garantia);

        var prazo = Contrato.CalcularPrazoMeses(dto.DataInicio, dto.DataFim);
        Secao("DA DURAÇÃO E DA PRORROGAÇÃO",
            $"A presente locação tem prazo determinado de {Formato.PrazoExtenso(prazo)}, contado de " +
            $"{Formato.DataExtenso(dto.DataInicio)} a {Formato.DataExtenso(dto.DataFim)}. Finda a vigência sem " +
            "notificação de qualquer das partes, a locação prorroga-se automaticamente por tempo indeterminado, " +
            "nos termos do art. 47 da Lei nº 8.245/91, permitida a retomada conforme o art. 46 e seguintes.");

        Secao("DA RESCISÃO E DA MULTA",
            dto.MultaRescisoriaAluguais > 0
                ? "Em caso de devolução antecipada do imóvel pelo LOCATÁRIO, este pagará multa compensatória " +
                  $"equivalente a {dto.MultaRescisoriaAluguais} ({Formato.NumeroExtenso(dto.MultaRescisoriaAluguais)}) " +
                  "aluguéis vigentes, limitada aos aluguéis vincendos, conforme jurisprudência do STJ. A multa não se " +
                  "aplica na hipótese de o LOCADOR retomar o imóvel para uso próprio, quando devida a multa " +
                  "recíproca, nos termos do art. 45 da Lei nº 8.245/91."
                : "A rescisão observará o disposto nos arts. 46 e 47 da Lei nº 8.245/91, sem multa compensatória pactuada.");

        foreach (var c in biblioteca)
        {
            Secao(c.Titulo.ToUpperInvariant(), c.Texto);
        }

        if (!string.IsNullOrWhiteSpace(dto.ClausulasExtras))
            Secao("DISPOSIÇÕES ESPECIAIS", dto.ClausulasExtras.Trim());

        return sb.ToString().TrimEnd();
    }

    private static DateOnly AddMonthsClamped(DateOnly date, int months)
    {
        try
        {
            return date.AddMonths(months);
        }
        catch (ArgumentOutOfRangeException)
        {
            return DateOnly.MaxValue;
        }
    }

    private static ContratoDto ToDto(Contrato c)
    {
        var partes = c.Partes
            .OrderBy(p => p.Papel != PartePapel.Locatario)
            .Select(p => new ParteDto(p.PessoaId, p.Papel, p.Pessoa!.Nome, p.Pessoa.CpfCnpj))
            .ToList();

        return new ContratoDto(
            c.Id, c.Numero, c.Status,
            c.ImovelId, c.Imovel!.Codigo,
            $"{c.Imovel.Logradouro}, {c.Imovel.Numero}",
            c.Imovel.Bairro, c.Imovel.Cidade, c.Imovel.CondominioNome,
            c.Imovel.Proprietario!.Nome,
            c.DataInicio, c.DataFim, c.PrazoMeses, c.DiaVencimento,
            c.ValorAluguel, c.ValorCondominio, c.ValorIptu,
            c.ValorAluguel + c.ValorCondominio + c.ValorIptu,
            c.TaxaAdministracaoPercentual,
            c.Garantia, c.ValorCaucao, c.SeguroFiancaNome,
            c.IndiceReajuste, c.PercentualReajusteFixo, c.MultaRescisoriaAluguais,
            c.ClausulasTexto, c.Observacoes,
            partes,
            c.Reajustes.OrderByDescending(r => r.Competencia)
                .Select(r => new ReajusteDto(r.Id, r.Competencia, r.Indice, r.Percentual, r.ValorAnterior, r.ValorNovo, r.AplicadoEm))
                .ToList(),
            c.CriadoEm, c.EncerradoEm, c.DataEncerramentoEfetiva, c.MultaCobrada, c.MotivoEncerramento);
    }
}
