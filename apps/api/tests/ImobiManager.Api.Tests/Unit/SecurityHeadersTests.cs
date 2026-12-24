using System.Security.Claims;
using ImobiManager.Api.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class SecurityHeadersTests
{
    /// <summary>Minimal response feature that actually runs OnStarting callbacks (like Kestrel).</summary>
    private sealed class StartingFeature : IHttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _callbacks = [];

        public int StatusCode { get; set; } = 200;
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = new MemoryStream();
        public bool HasStarted => false;

        public void OnStarting(Func<object, Task> callback, object state) => _callbacks.Add((callback, state));

        public void OnCompleted(Func<object, Task> callback, object state) { }

        public async Task FireOnStartingAsync()
        {
            foreach (var (callback, state) in _callbacks)
                await callback(state);
        }
    }

    private static async Task<(DefaultHttpContext Context, StartingFeature Feature)> RunAsync(string path, bool authenticated)
    {
        var feature = new StartingFeature();
        var ctx = new DefaultHttpContext();
        ctx.Features.Set<IHttpResponseFeature>(feature);
        ctx.Request.Path = path;
        if (authenticated)
            ctx.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "1")], "test"));

        var middleware = new SecurityHeadersMiddleware(_ => Task.CompletedTask);
        await middleware.InvokeAsync(ctx);
        await feature.FireOnStartingAsync();
        return (ctx, feature);
    }

    [Fact]
    public async Task ApiRoute_GetsSecurityHeadersAndCsp()
    {
        var (_, feature) = await RunAsync("/api/contratos", authenticated: false);

        Assert.Equal("nosniff", feature.Headers["X-Content-Type-Options"]);
        Assert.Equal("DENY", feature.Headers["X-Frame-Options"]);
        Assert.Equal("no-referrer", feature.Headers["Referrer-Policy"]);
        Assert.Contains("default-src 'none'", feature.Headers["Content-Security-Policy"].ToString());
        Assert.Empty(feature.Headers.CacheControl.ToString());
    }

    [Fact]
    public async Task AuthenticatedRequest_IsNotCached()
    {
        var (_, feature) = await RunAsync("/api/contratos", authenticated: true);

        Assert.Equal("no-store", feature.Headers.CacheControl.ToString());
    }

    [Fact]
    public async Task NonApiRoute_KeepsUiWorking_NoCsp()
    {
        var (_, feature) = await RunAsync("/hangfire", authenticated: false);

        Assert.Equal("nosniff", feature.Headers["X-Content-Type-Options"]);
        Assert.Empty(feature.Headers["Content-Security-Policy"].ToString());
    }
}
