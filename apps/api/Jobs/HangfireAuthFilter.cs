using Hangfire.Dashboard;

namespace ImobiManager.Api.Jobs;

/// <summary>RF-AUT-03: dashboard do Hangfire acessível apenas para Admin.</summary>
public class HangfireAuthFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var http = context.GetHttpContext();
        return http?.User?.Identity?.IsAuthenticated == true && http.User.IsInRole("Admin");
    }
}
