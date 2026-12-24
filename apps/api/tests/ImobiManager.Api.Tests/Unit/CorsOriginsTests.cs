using ImobiManager.Api.Common;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class CorsOriginsTests
{
    [Fact]
    public void Production_AcceptsHttpsOrigins()
    {
        string[] configured = ["https://painel.empresa.com", "https://site.empresa.com"];
        Assert.Equal(configured, CorsOrigins.Resolve(configured, isProduction: true));
    }

    [Fact]
    public void Production_RejectsMissingOrigins()
        => Assert.Throws<InvalidOperationException>(() => CorsOrigins.Resolve(null, isProduction: true));

    [Fact]
    public void Production_RejectsEmptyOriginList()
        => Assert.Throws<InvalidOperationException>(() => CorsOrigins.Resolve([], isProduction: true));

    [Theory]
    [InlineData("http://painel.empresa.com")]        // plain HTTP
    [InlineData("http://localhost:5173")]            // dev default, never in production
    [InlineData("https://")]                         // no host
    [InlineData("painel.empresa.com")]               // not absolute
    [InlineData("")]
    public void Production_RejectsNonHttpsOrigins(string origin)
        => Assert.Throws<InvalidOperationException>(() => CorsOrigins.Resolve([origin], isProduction: true));

    [Fact]
    public void Development_AllowsLocalhostOrigins()
    {
        string[] configured = ["http://localhost:5173", "http://127.0.0.1:5173"];
        Assert.Equal(configured, CorsOrigins.Resolve(configured, isProduction: false));
        Assert.Empty(CorsOrigins.Resolve(null, isProduction: false));
    }

    [Fact]
    public void Policy_RestrictsMethodsAndHeaders()
    {
        Assert.Equal(["GET", "POST", "PUT", "DELETE"], CorsOrigins.AllowedMethods);
        Assert.Equal(["Authorization", "Content-Type", "X-Api-Token"], CorsOrigins.AllowedHeaders);
    }
}
