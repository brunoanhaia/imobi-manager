using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

namespace ImobiManager.Api.Common;

/// <summary>
/// Client IP resolution behind a reverse proxy (ForwardedHeaders) and the
/// per-IP rate limit policies shared by the API pipeline.
/// </summary>
public static class HttpProtection
{
    public const int GlobalPerMinute = 300;
    public const int LoginPerMinute = 10;
    public const int PublicaPerMinute = 60;
    public const int LeadsPerMinute = 5;
    public const int PdfPerMinute = 10;
    public const int FeedsPerMinute = 10;

    /// <summary>
    /// Trusts X-Forwarded-For / X-Forwarded-Proto only from the proxies listed in
    /// ForwardedHeaders:KnownProxies (IPs) and ForwardedHeaders:KnownNetworks (CIDR).
    /// Without configuration only loopback proxies are trusted (framework default),
    /// so a spoofed X-Forwarded-For from the internet is ignored.
    /// </summary>
    public static IServiceCollection AddProxyForwardedHeaders(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.ForwardLimit = 1;

            var proxies = config.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
            var networks = config.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [];
            if (proxies.Length == 0 && networks.Length == 0) return;

            o.KnownProxies.Clear();
            o.KnownIPNetworks.Clear();
            foreach (var proxy in proxies) o.KnownProxies.Add(IPAddress.Parse(proxy));
            foreach (var network in networks) o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        });
        return services;
    }

    /// <summary>Fixed window (1 minute) per client IP: global, login, publica, leads, pdf, feeds.</summary>
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx => PerIp(ctx, GlobalPerMinute));
            o.AddPolicy("login", ctx => PerIp(ctx, LoginPerMinute));
            o.AddPolicy("publica", ctx => PerIp(ctx, PublicaPerMinute));
            o.AddPolicy("leads", ctx => PerIp(ctx, LeadsPerMinute));
            o.AddPolicy("pdf", ctx => PerIp(ctx, PdfPerMinute));
            o.AddPolicy("feeds", ctx => PerIp(ctx, FeedsPerMinute));
        });
        return services;
    }

    private static RateLimitPartition<string> PerIp(HttpContext ctx, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
            });
}
