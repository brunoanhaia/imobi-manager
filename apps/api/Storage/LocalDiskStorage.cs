using ImobiManager.Api.Common;
using Microsoft.Extensions.Options;

namespace ImobiManager.Api.Storage;

public class StorageOptions
{
    /// <summary>"LocalDisk" (padrão em dev) ou "Minio".</summary>
    public string Provider { get; set; } = "LocalDisk";
    public string LocalRoot { get; set; } = "./data/storage";
    public string MinioEndpoint { get; set; } = "localhost:9000";
    public string MinioAccessKey { get; set; } = string.Empty;
    public string MinioSecretKey { get; set; } = string.Empty;
    public bool MinioSecure { get; set; } = false;
    public string MinioBucket { get; set; } = "imobi";
}

/// <summary>Armazenamento em disco local — sem dependência externa (dev).</summary>
public class LocalDiskStorage(IOptions<StorageOptions> options) : IFileStorage
{
    private readonly string _root = options.Value.LocalRoot;

    private string FullPath(string storageKey)
    {
        // Defense in depth against path traversal: keys are generated internally,
        // but any key that is rooted, contains "..", backslashes or NUL is rejected
        // before touching the disk.
        if (string.IsNullOrWhiteSpace(storageKey) || Path.IsPathRooted(storageKey)
            || storageKey.Contains("..") || storageKey.Contains('\\') || storageKey.Contains('\0'))
            throw new AppException(400, "Chave de armazenamento inválida.");

        // Trailing separator avoids sibling-prefix matches (e.g. ".../storage-backup").
        var root = Path.GetFullPath(_root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(Path.Combine(root, storageKey));
        if (!path.StartsWith(root, StringComparison.Ordinal))
            throw new AppException(400, "Chave de armazenamento inválida.");
        return path;
    }

    public async Task<string> SaveAsync(string prefixo, string nomeArquivo, Stream conteudo, string contentType)
    {
        var key = $"{prefixo}/{Guid.NewGuid():N}{Path.GetExtension(nomeArquivo).ToLowerInvariant()}";
        var path = FullPath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = File.Create(path);
        await conteudo.CopyToAsync(file);
        return key;
    }

    public Task<(Stream Stream, string ContentType)> OpenReadAsync(string storageKey)
    {
        var path = FullPath(storageKey);
        if (!File.Exists(path)) throw new NotFoundException("Arquivo não encontrado no armazenamento.");
        var contentType = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };
        return Task.FromResult<(Stream, string)>((File.OpenRead(path), contentType));
    }

    public Task DeleteAsync(string storageKey)
    {
        var path = FullPath(storageKey);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    public Task<bool> HealthCheckAsync() => Task.FromResult(Directory.Exists(_root) || CreateRoot());

    private bool CreateRoot()
    {
        try { Directory.CreateDirectory(_root); return true; }
        catch { return false; }
    }
}
