using System.IO.Pipelines;
using ImobiManager.Api.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel;
using Minio.DataModel.Args;
using Minio.Exceptions;

namespace ImobiManager.Api.Storage;

/// <summary>Armazenamento MinIO/S3 — usado em produção (config Storage:Provider=Minio).</summary>
public class MinioStorage : IFileStorage
{
    public const string DefaultContentType = "application/octet-stream";

    private readonly StorageOptions _opts;
    private readonly Lazy<IMinioClient> _client;

    public MinioStorage(IOptions<StorageOptions> options)
    {
        _opts = options.Value;
        // Lazy guarantees a single, thread-safe client initialization under concurrent requests.
        _client = new Lazy<IMinioClient>(() => new MinioClient()
            .WithEndpoint(_opts.MinioEndpoint)
            .WithCredentials(_opts.MinioAccessKey, _opts.MinioSecretKey)
            .WithSSL(_opts.MinioSecure)
            .Build());
    }

    private IMinioClient Client => _client.Value;

    /// <summary>
    /// Production guard: MinIO must use TLS and real credentials instead of shipping silently insecure.
    /// </summary>
    public static void ValidateProduction(IConfiguration configuration)
    {
        if (!string.Equals(configuration["Storage:Provider"], "Minio", StringComparison.OrdinalIgnoreCase)) return;

        if (!configuration.GetValue("Storage:MinioSecure", true))
            throw new InvalidOperationException(
                "Em produção com Storage:Provider=Minio, Storage:MinioSecure deve ser true (Storage__MinioSecure=true).");

        if (string.IsNullOrWhiteSpace(configuration["Storage:MinioAccessKey"]) ||
            string.IsNullOrWhiteSpace(configuration["Storage:MinioSecretKey"]))
            throw new InvalidOperationException(
                "Em produção com Storage:Provider=Minio, defina Storage__MinioAccessKey e Storage__MinioSecretKey.");
    }

    public async Task<string> SaveAsync(string prefixo, string nomeArquivo, Stream conteudo, string contentType)
    {
        await EnsureBucketAsync();
        var key = $"{prefixo}/{Guid.NewGuid():N}{Path.GetExtension(nomeArquivo).ToLowerInvariant()}";
        await Client.PutObjectAsync(new PutObjectArgs()
            .WithBucket(_opts.MinioBucket)
            .WithObject(key)
            .WithObjectSize(conteudo.Length)
            .WithStreamData(conteudo)
            .WithContentType(contentType));
        return key;
    }

    public async Task<(Stream Stream, string ContentType)> OpenReadAsync(string storageKey, CancellationToken ct = default)
    {
        ObjectStat stat;
        try
        {
            stat = await Client.StatObjectAsync(new StatObjectArgs()
                .WithBucket(_opts.MinioBucket)
                .WithObject(storageKey), ct);
        }
        catch (ObjectNotFoundException)
        {
            throw new NotFoundException("Arquivo não encontrado no armazenamento.");
        }

        // Stream through a Pipe: no full-file buffering in memory (uploads can reach 15 MB).
        var pipe = new Pipe();
        _ = Task.Run(async () =>
        {
            try
            {
                await Client.GetObjectAsync(new GetObjectArgs()
                    .WithBucket(_opts.MinioBucket)
                    .WithObject(storageKey)
                    .WithCallbackStream(async (stream, copyCt) => await stream.CopyToAsync(pipe.Writer.AsStream(), copyCt)), ct);
                await pipe.Writer.CompleteAsync();
            }
            catch (Exception ex)
            {
                try { await pipe.Writer.CompleteAsync(ex); } catch { /* consumer already closed the pipe */ }
            }
        });

        var contentType = string.IsNullOrWhiteSpace(stat.ContentType) || stat.ContentType == DefaultContentType
            ? FileSignature.ContentTypeForKey(storageKey)
            : stat.ContentType;
        return (pipe.Reader.AsStream(), contentType);
    }

    public async Task DeleteAsync(string storageKey)
    {
        await Client.RemoveObjectAsync(new RemoveObjectArgs()
            .WithBucket(_opts.MinioBucket)
            .WithObject(storageKey));
    }

    public async Task<bool> HealthCheckAsync()
    {
        try
        {
            await EnsureBucketAsync();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task EnsureBucketAsync()
    {
        var exists = await Client.BucketExistsAsync(new BucketExistsArgs().WithBucket(_opts.MinioBucket));
        if (!exists)
        {
            await Client.MakeBucketAsync(new MakeBucketArgs().WithBucket(_opts.MinioBucket));
        }
    }
}
