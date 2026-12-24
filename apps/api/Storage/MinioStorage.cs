using ImobiManager.Api.Common;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;

namespace ImobiManager.Api.Storage;

/// <summary>Armazenamento MinIO/S3 — usado em produção (config Storage:Provider=Minio).</summary>
public class MinioStorage(IOptions<StorageOptions> options) : IFileStorage
{
    private readonly StorageOptions _opts = options.Value;
    private IMinioClient? _client;

    private IMinioClient Client =>
        _client ??= new MinioClient()
            .WithEndpoint(_opts.MinioEndpoint)
            .WithCredentials(_opts.MinioAccessKey, _opts.MinioSecretKey)
            .WithSSL(_opts.MinioSecure)
            .Build();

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

    public async Task<(Stream Stream, string ContentType)> OpenReadAsync(string storageKey)
    {
        var ms = new MemoryStream();
        await Client.GetObjectAsync(new GetObjectArgs()
            .WithBucket(_opts.MinioBucket)
            .WithObject(storageKey)
            .WithCallbackStream(stream => stream.CopyTo(ms)));
        ms.Position = 0;
        return (ms, FileSignature.ContentTypeForKey(storageKey));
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
