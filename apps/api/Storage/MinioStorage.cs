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
    /// Production guard: MinIO needs real credentials. TLS is not enforced here because the shipped
    /// stack keeps MinIO on a private Compose network with no published ports
    /// (docker-compose.prod.yml); publishing it requires TLS — set Storage__MinioSecure=true and
    /// terminate TLS in front of it.
    /// </summary>
    public static void ValidateProduction(IConfiguration configuration)
    {
        if (!string.Equals(configuration["Storage:Provider"], "Minio", StringComparison.OrdinalIgnoreCase)) return;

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
        // The returned wrapper cancels the transfer when the consumer disposes the stream.
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token = cts.Token;
        var pipe = new Pipe();
        _ = PumpAsync(storageKey, pipe, cts, token);

        var contentType = string.IsNullOrWhiteSpace(stat.ContentType) || stat.ContentType == DefaultContentType
            ? FileSignature.ContentTypeForKey(storageKey)
            : stat.ContentType;
        return (new AbortOnDisposeStream(pipe.Reader.AsStream(), cts), contentType);
    }

    private async Task PumpAsync(string storageKey, Pipe pipe, CancellationTokenSource cts, CancellationToken ct)
    {
        try
        {
            await Client.GetObjectAsync(new GetObjectArgs()
                .WithBucket(_opts.MinioBucket)
                .WithObject(storageKey)
                .WithCallbackStream(async (stream, copyCt) =>
                {
                    using var copyCts = CancellationTokenSource.CreateLinkedTokenSource(copyCt, ct);
                    await stream.CopyToAsync(pipe.Writer.AsStream(), copyCts.Token);
                }), ct);
            await pipe.Writer.CompleteAsync();
        }
        catch (Exception ex)
        {
            try { await pipe.Writer.CompleteAsync(ex); } catch { /* consumer already closed the pipe */ }
        }
        finally { cts.Dispose(); }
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

    private sealed class AbortOnDisposeStream(Stream inner, CancellationTokenSource cts) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override int Read(Span<byte> buffer) => inner.Read(buffer);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            inner.ReadAsync(buffer, cancellationToken);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            inner.ReadAsync(buffer, offset, count, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);

        private void Abort()
        {
            try { cts.Cancel(); } catch (ObjectDisposedException) { /* transfer already finished */ }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Abort();
                inner.Dispose();
            }
            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            Abort();
            await inner.DisposeAsync();
        }
    }
}
