using System.ComponentModel.DataAnnotations;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record MensalidadeDto(
    int Id,
    int ContratoId,
    string ContratoNumero,
    int ImovelId,
    string ImovelEndereco,
    string LocatarioNome,
    string ProprietarioNome,
    DateOnly Competencia,
    DateOnly Vencimento,
    decimal ValorAluguel,
    decimal ValorCondominio,
    decimal ValorIptu,
    decimal ValorTotal,
    int Sequencia,
    MensalidadeStatus Status,
    DateOnly? DataPagamento,
    decimal? ValorPago,
    FormaPagamento? FormaPagamento,
    string? Observacao,
    /// <summary>Valor líquido repassado ao proprietário (aluguel − taxa de administração).</summary>
    decimal ValorRepasseLiquido,
    /// <summary>Encargos moratórios (B6): dias em atraso quando status Atrasado.</summary>
    int? DiasAtraso,
    /// <summary>Multa moratória (10% sobre o valor devido).</summary>
    decimal? MultaMora,
    /// <summary>Juros de mora (1% ao mês pro rata die).</summary>
    decimal? JurosMora
);

public record BaixarMensalidadeDto(
    DateOnly? DataPagamento,
    [param: Range(0.0, 1000000000000.0)] decimal? ValorPago,
    [param: EnumDataType(typeof(FormaPagamento))] FormaPagamento FormaPagamento,
    [param: MaxLength(500)] string? Observacao);
