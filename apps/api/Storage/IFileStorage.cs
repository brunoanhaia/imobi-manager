namespace ImobiManager.Api.Storage;

/// <summary>
/// Abstração de armazenamento de arquivos (fotos e documentos).
/// Implementações: LocalDisk (dev, padrão) e MinIO (produção).
/// </summary>
public interface IFileStorage
{
    /// <summary>Salva o stream e retorna a chave de armazenamento.</summary>
    Task<string> SaveAsync(string prefixo, string nomeArquivo, Stream conteudo, string contentType);

    Task<(Stream Stream, string ContentType)> OpenReadAsync(string storageKey, CancellationToken ct = default);

    Task DeleteAsync(string storageKey);

    /// <summary>Verifica se o provedor está operacional (usado no startup).</summary>
    Task<bool> HealthCheckAsync();
}

public static class FileStorageExtensions
{
    /// <summary>Best-effort removal of keys written before a failed save; never hides the original error.</summary>
    public static async Task DeleteAllQuietlyAsync(this IFileStorage storage, IEnumerable<string> keys)
    {
        foreach (var key in keys)
        {
            try { await storage.DeleteAsync(key); } catch { /* best effort */ }
        }
    }
}
