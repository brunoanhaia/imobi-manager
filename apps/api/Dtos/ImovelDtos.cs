using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record CreateUpdateImovelDto(
    TipoImovel TipoImovel,
    int ProprietarioId,
    string Logradouro,
    string Numero,
    string? Complemento,
    string Bairro,
    string Cidade,
    string Uf,
    string Cep,
    string? CondominioNome,
    int Quartos,
    int Banheiros,
    int Vagas,
    decimal? AreaUtil,
    decimal? AreaTotal,
    FinalidadeImovel Finalidade,
    decimal ValorAluguel,
    decimal? ValorVenda,
    decimal ValorCondominio,
    decimal ValorIptu,
    decimal TaxaAdministracaoPercentual,
    string? Descricao,
    string? ObservacoesInternas,
    // ---- anúncio e publicação (Fase 2)
    string? AnuncioTitulo,
    string? AnuncioDescricao,
    bool PublicarZapVivaReal,
    bool PublicarOlx,
    bool PublicarSite
);

public record FotoDto(int Id, string NomeArquivo, int Ordem, bool Capa);

public record ImovelResumoDto(
    int Id,
    string Codigo,
    TipoImovel TipoImovel,
    StatusImovel Status,
    FinalidadeImovel Finalidade,
    string Endereco,
    string Bairro,
    string Cidade,
    int Quartos,
    int Vagas,
    decimal ValorAluguel,
    decimal? ValorVenda,
    decimal ValorCondominio,
    decimal ValorIptu,
    int? FotoCapaId
);

public record ImovelDto(
    int Id,
    string Codigo,
    TipoImovel TipoImovel,
    StatusImovel Status,
    FinalidadeImovel Finalidade,
    PessoaResumoDto Proprietario,
    string Logradouro,
    string Numero,
    string? Complemento,
    string Bairro,
    string Cidade,
    string Uf,
    string Cep,
    string? CondominioNome,
    int Quartos,
    int Banheiros,
    int Vagas,
    decimal? AreaUtil,
    decimal? AreaTotal,
    decimal ValorAluguel,
    decimal? ValorVenda,
    decimal ValorCondominio,
    decimal ValorIptu,
    decimal TaxaAdministracaoPercentual,
    string? Descricao,
    string? ObservacoesInternas,
    string? AnuncioTitulo,
    string? AnuncioDescricao,
    bool PublicarZapVivaReal,
    bool PublicarOlx,
    bool PublicarSite,
    IReadOnlyList<FotoDto> Fotos,
    DateTime CriadoEm
);
