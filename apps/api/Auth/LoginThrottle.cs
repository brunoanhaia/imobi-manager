using Microsoft.Extensions.Caching.Memory;

namespace ImobiManager.Api.Auth;

/// <summary>
/// Per-account failed-login lockout. The counter lives in the in-process cache:
/// ponytail: single-instance only — move to a shared store (e.g. Redis/DB) when
/// the API runs with more than one replica.
/// </summary>
public class LoginThrottle(IMemoryCache cache)
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan FailureWindow = TimeSpan.FromMinutes(15);

    private static string Key(string email) => $"login-failures:{email}";

    public bool IsLockedOut(string email) =>
        cache.TryGetValue(Key(email), out int failures) && failures >= MaxFailures;

    public void RegisterFailure(string email)
    {
        cache.TryGetValue(Key(email), out int failures);
        cache.Set(Key(email), failures + 1, FailureWindow);
    }

    public void Reset(string email) => cache.Remove(Key(email));
}
