using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record CreateParteDto(int PessoaId, PartePapel Papel);

public record CreateContratoDto(
    int ImovelId,
    DateOnly DataInicio,
    DateOnly DataFim,
    int DiaVencimento,
    decimal ValorAluguel,
    decimal? ValorCondominio,
    decimal? ValorIptu,
    decimal TaxaAdministracaoPercentual,
    GarantiaTipo Garantia,
    decimal? ValorCaucao,
    string? SeguroFiancaNome,
    IndiceReajuste IndiceReajuste,
    decimal? PercentualReajusteFixo,
    int MultaRescisoriaAluguais,
    List<CreateParteDto> Partes,
    List<int> ClausulaIds,
    string? ClausulasExtras,
    string? Observacoes
);

public record ParteDto(int PessoaId, PartePapel Papel, string Nome, string? CpfCnpj);

public record ContratoResumoDto(
    int Id,
    string Numero,
    ContratoStatus Status,
    string ImovelCodigo,
    string ImovelEndereco,
    string LocatarioNome,
    DateOnly DataInicio,
    DateOnly DataFim,
    decimal ValorAluguel,
    decimal ValorTotal,
    int MensalidadesPendentes
);

public record ReajusteDto(
    int Id,
    DateOnly Competencia,
    IndiceReajuste Indice,
    decimal Percentual,
    decimal ValorAnterior,
    decimal ValorNovo,
    DateTime AplicadoEm
);

public record ContratoDto(
    int Id,
    string Numero,
    ContratoStatus Status,
    int ImovelId,
    string ImovelCodigo,
    string ImovelEndereco,
    string ImovelBairro,
    string ImovelCidade,
    string? ImovelCondominio,
    string ProprietarioNome,
    DateOnly DataInicio,
    DateOnly DataFim,
    int PrazoMeses,
    int DiaVencimento,
    decimal ValorAluguel,
    decimal ValorCondominio,
    decimal ValorIptu,
    decimal ValorTotalMensal,
    decimal TaxaAdministracaoPercentual,
    GarantiaTipo Garantia,
    decimal? ValorCaucao,
    string? SeguroFiancaNome,
    IndiceReajuste IndiceReajuste,
    decimal? PercentualReajusteFixo,
    int MultaRescisoriaAluguais,
    string ClausulasTexto,
    string? Observacoes,
    IReadOnlyList<ParteDto> Partes,
    IReadOnlyList<ReajusteDto> Reajustes,
    DateTime CriadoEm,
    DateTime? EncerradoEm,
    DateOnly? DataEncerramentoEfetiva,
    decimal? MultaCobrada,
    string? MotivoEncerramento
);

/// <summary>Pendência documental que bloqueia a criação do contrato.</summary>
public record PendenciaDocumentalDto(int PessoaId, string PessoaNome, PartePapel Papel, List<DocumentoTipo> TiposPendentes);

public record EncerrarContratoDto(DateOnly DataEfetiva, string? Motivo);

public record EncerrarContratoResultDto(ContratoStatus Status, decimal MultaCobrada, int MensalidadesCanceladas);

public record RenovarContratoDto(DateOnly NovaDataFim, decimal? NovoValorAluguel);

public record ReajustarContratoDto(DateOnly Competencia, decimal Percentual);

public record ReajusteResultadoDto(decimal ValorAnterior, decimal ValorNovo, int MensalidadesAtualizadas);
