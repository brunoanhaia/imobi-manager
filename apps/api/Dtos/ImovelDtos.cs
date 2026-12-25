using System.ComponentModel.DataAnnotations;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record CreateUpdateImovelDto(
    [param: EnumDataType(typeof(TipoImovel))] TipoImovel TipoImovel,
    [param: Range(1, int.MaxValue)] int ProprietarioId,
    [param: Required, MaxLength(200)] string Logradouro,
    [param: Required, MaxLength(20)] string Numero,
    [param: MaxLength(100)] string? Complemento,
    [param: Required, MaxLength(100)] string Bairro,
    [param: Required, MaxLength(100)] string Cidade,
    [param: Required, MaxLength(2)] string Uf,
    [param: Required, MaxLength(10)] string Cep,
    [param: MaxLength(120)] string? CondominioNome,
    [param: Range(0, 100)] int Quartos,
    [param: Range(0, 100)] int Banheiros,
    [param: Range(0, 100)] int Vagas,
    [param: Range(0.0, 1000000000000.0)] decimal? AreaUtil,
    [param: Range(0.0, 1000000000000.0)] decimal? AreaTotal,
    [param: EnumDataType(typeof(FinalidadeImovel))] FinalidadeImovel Finalidade,
    [param: Range(0.0, 1000000000000.0)] decimal ValorAluguel,
    [param: Range(0.0, 1000000000000.0)] decimal? ValorVenda,
    [param: Range(0.0, 1000000000000.0)] decimal ValorCondominio,
    [param: Range(0.0, 1000000000000.0)] decimal ValorIptu,
    [param: Range(0.0, 100.0)] decimal TaxaAdministracaoPercentual,
    string? Descricao,
    string? ObservacoesInternas,
    // ---- anúncio e publicação (Fase 2)
    [param: MaxLength(150)] string? AnuncioTitulo,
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
