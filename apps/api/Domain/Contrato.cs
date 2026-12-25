namespace ImobiManager.Api.Domain;

/// <summary>Cláusula da biblioteca — reutilizável entre contratos, versionada.</summary>
public class Clausula
{
    public int Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Texto { get; set; } = string.Empty;
    public int Ordem { get; set; }
    public bool Ativa { get; set; } = true;
    public int Versao { get; set; } = 1;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}

public class Contrato
{
    public int Id { get; set; }
    /// <summary>Número sequencial (CT-2026-0001), gerado automaticamente.</summary>
    public string Numero { get; set; } = string.Empty;

    public int ImovelId { get; set; }
    public Imovel? Imovel { get; set; }

    public DateOnly DataInicio { get; set; }
    public DateOnly DataFim { get; set; }
    public int DiaVencimento { get; set; } = 10;

    public decimal ValorAluguel { get; set; }
    public decimal ValorCondominio { get; set; }
    public decimal ValorIptu { get; set; }
    public decimal TaxaAdministracaoPercentual { get; set; }

    public GarantiaTipo Garantia { get; set; } = GarantiaTipo.Nenhuma;
    public decimal? ValorCaucao { get; set; }
    public string? SeguroFiancaNome { get; set; }

    public IndiceReajuste IndiceReajuste { get; set; } = IndiceReajuste.IGPM;
    /// <summary>Usado apenas quando o índice é percentual fixo.</summary>
    public decimal? PercentualReajusteFixo { get; set; }
    /// <summary>Quantidade de aluguéis cobrados como multa em caso de rescisão antecipada (máx. meses restantes).</summary>
    public int MultaRescisoriaAluguais { get; set; } = 3;

    /// <summary>Texto consolidado das cláusulas do contrato, composto no momento da criação.</summary>
    public string ClausulasTexto { get; set; } = string.Empty;
    public string? Observacoes { get; set; }

    public ContratoStatus Status { get; set; } = ContratoStatus.Ativo;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? EncerradoEm { get; set; }
    public DateOnly? DataEncerramentoEfetiva { get; set; }
    /// <summary>Multa aplicada na rescisão antecipada, se houver.</summary>
    public decimal? MultaCobrada { get; set; }
    public string? MotivoEncerramento { get; set; }

    public List<ContratoParte> Partes { get; set; } = new();
    public List<Mensalidade> Mensalidades { get; set; } = new();
    public List<Reajuste> Reajustes { get; set; } = new();

    public int PrazoMeses => CalcularPrazoMeses(DataInicio, DataFim);

    /// <summary>
    /// Contract term in months: the end month counts only when the end day is past the
    /// start day. End date on the anniversary closes the Nth month (15/01/2026→15/01/2027
    /// is 12 months; →16/01/2027 is 13); end == start + 240 months reports 240.
    /// </summary>
    public static int CalcularPrazoMeses(DateOnly dataInicio, DateOnly dataFim)
        => ((dataFim.Year - dataInicio.Year) * 12) + dataFim.Month - dataInicio.Month
           + (dataFim.Day > dataInicio.Day ? 1 : 0);
}

public class ContratoParte
{
    public int Id { get; set; }
    public int ContratoId { get; set; }
    public Contrato? Contrato { get; set; }
    public int PessoaId { get; set; }
    public Pessoa? Pessoa { get; set; }
    public PartePapel Papel { get; set; } = PartePapel.Locatario;
}

/// <summary>Histórico de reajustes aplicados (para auditoria e recibo).</summary>
public class Reajuste
{
    public int Id { get; set; }
    public int ContratoId { get; set; }
    public Contrato? Contrato { get; set; }
    /// <summary>Competência (dia 1 do mês) a partir da qual o novo valor vale.</summary>
    public DateOnly Competencia { get; set; }
    public IndiceReajuste Indice { get; set; }
    public decimal Percentual { get; set; }
    public decimal ValorAnterior { get; set; }
    public decimal ValorNovo { get; set; }
    public int AplicadoPorId { get; set; }
    public DateTime AplicadoEm { get; set; } = DateTime.UtcNow;
}

/// <summary>Cobrança mensal gerada a partir da vigência do contrato.</summary>
public class Mensalidade
{
    public int Id { get; set; }
    public int ContratoId { get; set; }
    public Contrato? Contrato { get; set; }
    /// <summary>Competência da mensalidade (armazenada como dia 1 do mês).</summary>
    public DateOnly Competencia { get; set; }
    public DateOnly Vencimento { get; set; }
    /// <summary>Aluguel do mês (o primeiro pode ser proporcional ao dia de início).</summary>
    public decimal ValorAluguel { get; set; }
    public decimal ValorCondominio { get; set; }
    public decimal ValorIptu { get; set; }
    public decimal ValorTotal => ValorAluguel + ValorCondominio + ValorIptu;
    public int Sequencia { get; set; }

    public MensalidadeStatus Status { get; set; } = MensalidadeStatus.Pendente;
    public DateOnly? DataPagamento { get; set; }
    public decimal? ValorPago { get; set; }
    public FormaPagamento? FormaPagamento { get; set; }
    public string? Observacao { get; set; }
    public int? BaixadoPorId { get; set; }
}
