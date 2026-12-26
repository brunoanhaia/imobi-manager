using ImobiManager.Api.Storage;
using Microsoft.Extensions.Configuration;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>#19 — fail-fast: Provider=Minio em Production exige credenciais (o compose publica MinIO apenas na rede interna).</summary>
public class MinioStorageGuardTests
{
    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();

    [Fact]
    public void Production_MinioDoComposeSemTls_ComCredenciais_Passa()
    {
        // docker-compose.prod.yml ships Minio on an internal-only network: no TLS is expected.
        var cfg = Config(("Storage:Provider", "Minio"), ("Storage:MinioSecure", "false"),
            ("Storage:MinioAccessKey", "a"), ("Storage:MinioSecretKey", "b"));
        MinioStorage.ValidateProduction(cfg);
    }

    [Fact]
    public void Production_MinioSemCredenciais_Lanca()
    {
        var cfg = Config(("Storage:Provider", "Minio"), ("Storage:MinioSecure", "true"),
            ("Storage:MinioAccessKey", "a"), ("Storage:MinioSecretKey", ""));
        Assert.Throws<InvalidOperationException>(() => MinioStorage.ValidateProduction(cfg));
    }

    [Fact]
    public void Production_LocalDisk_OuMinioValido_Passa()
    {
        MinioStorage.ValidateProduction(Config(("Storage:Provider", "LocalDisk")));
        MinioStorage.ValidateProduction(Config(("Storage:Provider", "Minio"), ("Storage:MinioSecure", "true"),
            ("Storage:MinioAccessKey", "a"), ("Storage:MinioSecretKey", "b")));
    }
}
