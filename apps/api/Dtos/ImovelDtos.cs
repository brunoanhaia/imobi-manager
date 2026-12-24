using System.ComponentModel.DataAnnotations;
using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

public record CreateUpdateImovelDto(
    [EnumDataType(typeof(TipoImovel))] TipoImovel TipoImovel,
    [Range(1, int.MaxValue)] int ProprietarioId,
    [Required, MaxLength(200)] string Logradouro,
    [Required, MaxLength(20)] string Numero,
    [MaxLength(100)] string? Complemento,
    [Required, MaxLength(100)] string Bairro,
    [Required, MaxLength(100)] string Cidade,
    [Required, MaxLength(2)] string Uf,
    [Required, MaxLength(10)] string Cep,
    [MaxLength(120)] string? CondominioNome,
    [Range(0, 1000)] int Quartos,
    [Range(0, 1000)] int Banheiros,
    [Range(0, 1000)] int Vagas,
    [Range(typeof(decimal), "0", "1000000")] decimal? AreaUtil,
    [Range(typeof(decimal), "0", "1000000")] decimal? AreaTotal,
    [EnumDataType(typeof(FinalidadeImovel))] FinalidadeImovel Finalidade,
    [Range(typeof(decimal), "0", "1000000000")] decimal ValorAluguel,
    [Range(typeof(decimal), "0", "1000000000")] decimal? ValorVenda,
    [Range(typeof(decimal), "0", "1000000000")] decimal ValorCondominio,
    [Range(typeof(decimal), "0", "1000000000")] decimal ValorIptu,
    [Range(typeof(decimal), "0", "100")] decimal TaxaAdministracaoPercentual,
    string? Descricao,
    string? ObservacoesInternas,
    // ---- anúncio e publicação (Fase 2)
    [MaxLength(150)] string? AnuncioTitulo,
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
