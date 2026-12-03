using ImobiManager.Api.Domain;

namespace ImobiManager.Api.Dtos;

/// <summary>Contrato público v1 (RF-APIPUB-01) — o site nunca recebe dados internos sensíveis.</summary>
public record PublicImovelResumoDto(
    int Id,
    string Codigo,
    string Titulo,
    TipoImovel Tipo,
    string Finalidade,
    string Bairro,
    string Cidade,
    string Uf,
    int Quartos,
    int Banheiros,
    int Vagas,
    decimal? AreaUtil,
    decimal? ValorAluguel,
    decimal? ValorVenda,
    decimal ValorCondominio,
    decimal ValorIptu,
    int? FotoCapaId
);

public record PublicImovelDto(
    int Id,
    string Codigo,
    string Titulo,
    string Descricao,
    TipoImovel Tipo,
    string Finalidade,
    string Bairro,
    string Cidade,
    string Uf,
    string? CondominioNome,
    int Quartos,
    int Banheiros,
    int Vagas,
    decimal? AreaUtil,
    decimal? AreaTotal,
    decimal? ValorAluguel,
    decimal? ValorVenda,
    decimal ValorCondominio,
    decimal ValorIptu,
    /// <summary>Ids das fotos — o site monta as URLs com o token da API.</summary>
    IReadOnlyList<int> FotoIds
);
