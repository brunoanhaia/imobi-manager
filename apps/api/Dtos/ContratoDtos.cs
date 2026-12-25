using System.ComponentModel.DataAnnotations;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record CreateParteDto(
    [param: Range(1, int.MaxValue)] int PessoaId,
    [param: EnumDataType(typeof(PartePapel))] PartePapel Papel);

public record CreateContratoDto(
    [param: Range(1, int.MaxValue)] int ImovelId,
    DateOnly DataInicio,
    DateOnly DataFim,
    [param: Range(1, 28)] int DiaVencimento,
    [param: Range(0.0, 1000000000000.0)] decimal ValorAluguel,
    [param: Range(0.0, 1000000000000.0)] decimal? ValorCondominio,
    [param: Range(0.0, 1000000000000.0)] decimal? ValorIptu,
    [param: Range(0.0, 100.0)] decimal TaxaAdministracaoPercentual,
    [param: EnumDataType(typeof(GarantiaTipo))] GarantiaTipo Garantia,
    [param: Range(0.0, 1000000000000.0)] decimal? ValorCaucao,
    [param: MaxLength(150)] string? SeguroFiancaNome,
    [param: EnumDataType(typeof(IndiceReajuste))] IndiceReajuste IndiceReajuste,
    [param: Range(0.0, 999.99)] decimal? PercentualReajusteFixo,
    [param: Range(0, 12)] int MultaRescisoriaAluguais,
    [param: Required] List<CreateParteDto> Partes,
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

public record EncerrarContratoDto(DateOnly DataEfetiva, [param: MaxLength(500)] string? Motivo);

public record EncerrarContratoResultDto(ContratoStatus Status, decimal MultaCobrada, int MensalidadesCanceladas);

public record RenovarContratoDto(
    DateOnly NovaDataFim,
    [param: Range(0.0, 1000000000000.0)] decimal? NovoValorAluguel);

public record ReajustarContratoDto(
    DateOnly Competencia,
    [param: Range(0.01, 50.0)] decimal Percentual);

public record ReajusteResultadoDto(decimal ValorAnterior, decimal ValorNovo, int MensalidadesAtualizadas);
