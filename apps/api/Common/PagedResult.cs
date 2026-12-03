namespace ImobiManager.Api.Common;

/// <summary>Resultado paginado padrão das listagens.</summary>
public record PagedResult<T>(IReadOnlyList<T> Items, int Pagina, int TamanhoPagina, int Total);

public static class Paging
{
    public const int TamanhoMaxPagina = 100;
    public const int TamanhoPadrao = 20;

    public static (int Pagina, int Tamanho) Normalizar(int? pagina, int? tamanho)
        => (pagina is > 0 ? pagina.Value : 1, tamanho is > 0 and <= TamanhoMaxPagina ? tamanho.Value : TamanhoPadrao);
}
