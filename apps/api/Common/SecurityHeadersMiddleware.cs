namespace ImobiManager.Api.Common;

/// <summary>
/// Baseline HTTP security headers (RNF-SEG-04): blocks MIME sniffing, framing and
/// referrer leakage, and keeps authenticated responses out of shared caches.
/// Set in OnStarting so error responses and short-circuited requests get them too.
/// CSP applies to <c>/api</c> only so the Scalar/Hangfire UIs keep working.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext ctx)
    {
        ctx.Response.OnStarting(() =>
        {
            var headers = ctx.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            if (ctx.Request.Path.StartsWithSegments("/api"))
                headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
            if (ctx.User.Identity?.IsAuthenticated == true)
                headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
        return next(ctx);
    }
}
