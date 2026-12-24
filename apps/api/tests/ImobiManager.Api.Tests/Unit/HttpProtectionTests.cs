using System.Net;
using ImobiManager.Api.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

/// <summary>
/// Exercises the real middleware pipeline pieces (ForwardedHeaders + rate limiter
/// policies) in a lightweight TestServer, without the database.
/// </summary>
public class HttpProtectionTests
{
    private static TestServer CreateServer(IPAddress? remoteIp, Dictionary<string, string?>? config = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(config ?? []).Build();
        var builder = new WebHostBuilder()
            .ConfigureServices(services =>
            {
                services.AddProxyForwardedHeaders(configuration);
                services.AddApiRateLimiting();
                services.AddRouting();
            })
            .Configure(app =>
            {
                app.Use(async (ctx, next) =>
                {
                    ctx.Connection.RemoteIpAddress = remoteIp;
                    await next();
                });
                app.UseForwardedHeaders();
                app.UseRouting();
                app.UseRateLimiter();
                app.UseEndpoints(endpoints =>
                {
                    endpoints.MapGet("/leads", () => Results.Ok()).RequireRateLimiting("leads");
                    endpoints.MapGet("/pdf", () => Results.Ok()).RequireRateLimiting("pdf");
                    endpoints.MapGet("/feeds", () => Results.Ok()).RequireRateLimiting("feeds");
                    endpoints.MapGet("/login", () => Results.Ok()).RequireRateLimiting("login");
                });
            });
        return new TestServer(builder);
    }

    private static async Task<HttpStatusCode> GetAsync(HttpClient client, string path, string? forwardedFor = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (forwardedFor is not null) request.Headers.Add("X-Forwarded-For", forwardedFor);
        var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    [Fact]
    public async Task TrustedProxy_ForwardedFor_SplitsClientBuckets()
    {
        using var server = CreateServer(IPAddress.Parse("10.0.0.1"), new()
        {
            ["ForwardedHeaders:KnownProxies:0"] = "10.0.0.1"
        });
        var client = server.CreateClient();

        for (var i = 0; i < HttpProtection.LeadsPerMinute; i++)
            Assert.Equal(HttpStatusCode.OK, await GetAsync(client, "/leads", "203.0.113.10"));

        Assert.Equal(HttpStatusCode.TooManyRequests, await GetAsync(client, "/leads", "203.0.113.10"));
        Assert.Equal(HttpStatusCode.OK, await GetAsync(client, "/leads", "203.0.113.11"));
    }

    [Fact]
    public async Task TrustedProxyNetwork_ForwardedFor_SplitsClientBuckets()
    {
        using var server = CreateServer(IPAddress.Parse("10.1.2.3"), new()
        {
            ["ForwardedHeaders:KnownNetworks:0"] = "10.0.0.0/8"
        });
        var client = server.CreateClient();

        for (var i = 0; i < HttpProtection.LeadsPerMinute; i++)
            Assert.Equal(HttpStatusCode.OK, await GetAsync(client, "/leads", "203.0.113.20"));

        Assert.Equal(HttpStatusCode.TooManyRequests, await GetAsync(client, "/leads", "203.0.113.20"));
        Assert.Equal(HttpStatusCode.OK, await GetAsync(client, "/leads", "203.0.113.21"));
    }

    [Fact]
    public async Task UntrustedProxy_ForwardedFor_IsIgnored()
    {
        using var server = CreateServer(IPAddress.Parse("198.51.100.7"), new()
        {
            ["ForwardedHeaders:KnownProxies:0"] = "10.0.0.1"
        });
        var client = server.CreateClient();

        // Spoofed X-Forwarded-For from an untrusted peer must not create fresh buckets.
        for (var i = 0; i < HttpProtection.LeadsPerMinute; i++)
            Assert.Equal(HttpStatusCode.OK, await GetAsync(client, "/leads", $"203.0.113.{i + 1}"));

        Assert.Equal(HttpStatusCode.TooManyRequests, await GetAsync(client, "/leads", "203.0.113.99"));
    }

    [Fact]
    public async Task DefaultConfiguration_TrustsLoopbackProxyOnly()
    {
        using var loopback = CreateServer(IPAddress.Loopback);
        var loopbackClient = loopback.CreateClient();
        for (var i = 0; i < HttpProtection.LeadsPerMinute; i++)
            Assert.Equal(HttpStatusCode.OK, await GetAsync(loopbackClient, "/leads", "203.0.113.30"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await GetAsync(loopbackClient, "/leads", "203.0.113.30"));
        Assert.Equal(HttpStatusCode.OK, await GetAsync(loopbackClient, "/leads", "203.0.113.31"));

        using var remote = CreateServer(IPAddress.Parse("198.51.100.8"));
        var remoteClient = remote.CreateClient();
        for (var i = 0; i < HttpProtection.LeadsPerMinute; i++)
            Assert.Equal(HttpStatusCode.OK, await GetAsync(remoteClient, "/leads", $"203.0.113.{i + 40}"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await GetAsync(remoteClient, "/leads", "203.0.113.50"));
    }

    [Theory]
    [InlineData("/leads", HttpProtection.LeadsPerMinute)]
    [InlineData("/pdf", HttpProtection.PdfPerMinute)]
    [InlineData("/feeds", HttpProtection.FeedsPerMinute)]
    [InlineData("/login", HttpProtection.LoginPerMinute)]
    public async Task Policy_EnforcesPerMinuteLimit(string path, int permitLimit)
    {
        using var server = CreateServer(IPAddress.Loopback);
        var client = server.CreateClient();

        for (var i = 0; i < permitLimit; i++)
            Assert.Equal(HttpStatusCode.OK, await GetAsync(client, path));

        Assert.Equal(HttpStatusCode.TooManyRequests, await GetAsync(client, path));
    }
}
