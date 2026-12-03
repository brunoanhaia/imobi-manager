using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record MensalidadeVencendoDto(
    int MensalidadeId,
    int ContratoId,
    string LocatarioNome,
    string ImovelEndereco,
    DateOnly Vencimento,
    decimal ValorTotal,
    MensalidadeStatus Status
);

public record ContratoExpirandoDto(
    int ContratoId,
    string Numero,
    string ImovelEndereco,
    string LocatarioNome,
    DateOnly DataFim,
    int DiasRestantes,
    decimal ValorAluguel
);

public record PendenciaDashboardDto(int PessoaId, string Nome, PapelPessoa Papeis, List<DocumentoTipo> TiposPendentes);

public record ArrecadacaoMesDto(string Competencia, decimal ValorArrecadado);

public record DashboardDto(
    int ImoveisDisponiveis,
    int ImoveisLocados,
    int ContratosAtivos,
    int LeadsNovos,
    decimal ReceitaMensalPrevista,
    int MensalidadesAVencer,
    decimal ValorAVencer,
    int MensalidadesVencidas,
    decimal ValorVencido,
    decimal ArrecadadoMesAtual,
    IReadOnlyList<MensalidadeVencendoDto> ProximasMensalidades,
    IReadOnlyList<ContratoExpirandoDto> ContratosAExpirar,
    IReadOnlyList<PendenciaDashboardDto> PendenciasDocumentais,
    IReadOnlyList<ArrecadacaoMesDto> ArrecadacaoUltimos6Meses
);
