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
    decimal ValorRepasseLiquido
);

public record BaixarMensalidadeDto(DateOnly? DataPagamento, decimal? ValorPago, FormaPagamento FormaPagamento, string? Observacao);
