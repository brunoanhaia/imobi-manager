using ImobiManager.Api.Controllers.PublicApi;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>#29 — public API cache key normalization and bounded cache entries.</summary>
public class ApiPublicaCacheTests
{
    [Fact]
    public void CacheKey_EquivalentDecimals_ProduceSameKey()
    {
        Assert.Equal(
            ApiPublicaController.CacheKey("imoveis", 1500m, 3),
            ApiPublicaController.CacheKey("imoveis", 1500.00m, 3));
        Assert.Equal(
            ApiPublicaController.CacheKey("imoveis", 1500m),
            ApiPublicaController.CacheKey("imoveis", 1500.0m));
    }

    [Fact]
    public void CacheKey_DifferentParams_ProduceDifferentKeys()
    {
        Assert.NotEqual(
            ApiPublicaController.CacheKey("imoveis", "casa", 2),
            ApiPublicaController.CacheKey("imoveis", "casa", 3));
        Assert.NotEqual(
            ApiPublicaController.CacheKey("imoveis", "casa"),
            ApiPublicaController.CacheKey("imoveis", "casa", null));
    }

    [Fact]
    public void CacheKey_TrimsSearch_AndNeverCarriesToken()
    {
        Assert.Equal(
            ApiPublicaController.CacheKey("imoveis", "casa"),
            ApiPublicaController.CacheKey("imoveis", " casa "));
        Assert.DoesNotContain("token", ApiPublicaController.CacheKey($"imovel:{7}"), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("publica:imovel:7:", ApiPublicaController.CacheKey($"imovel:{7}"));
    }

    [Fact]
    public void CacheEntry_HasSizeOne_SoBoundedCacheAcceptsIt()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 2 });
        var entry = ApiPublicaController.CacheEntry(60);

        Assert.Equal(1, entry.Size);
        Assert.Equal(TimeSpan.FromSeconds(60), entry.AbsoluteExpirationRelativeToNow);

        // Without Size on the entry, Set would throw when the cache has a SizeLimit.
        cache.Set("k1", 1, ApiPublicaController.CacheEntry(60));
        Assert.True(cache.TryGetValue("k1", out int _));

        // Beyond the limit the cache evicts instead of growing (no exception).
        for (var i = 0; i < 10; i++) cache.Set($"k{i}", i, ApiPublicaController.CacheEntry(60));
    }
}
