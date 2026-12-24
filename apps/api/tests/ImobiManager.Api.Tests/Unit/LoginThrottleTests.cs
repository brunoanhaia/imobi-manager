using ImobiManager.Api.Services;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class LoginThrottleTests
{
    [Fact]
    public void ConcurrentFailures_AreAllCounted()
    {
        var throttle = new LoginThrottle();
        var now = DateTimeOffset.UtcNow;

        var attempts = Enumerable.Range(0, 20).AsParallel()
            .Select(_ => throttle.RegisterFailure("user@example.com", now))
            .OrderBy(x => x)
            .ToArray();

        Assert.Equal(Enumerable.Range(1, LoginThrottle.MaxFailedAttempts)
            .Concat(Enumerable.Repeat(LoginThrottle.MaxFailedAttempts, 15)), attempts);
    }

    [Fact]
    public void Reset_ClearsFailures()
    {
        var throttle = new LoginThrottle();
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < LoginThrottle.MaxFailedAttempts; i++)
            throttle.RegisterFailure("user@example.com", now);

        throttle.Reset("user@example.com");

        Assert.Equal(1, throttle.RegisterFailure("user@example.com", now));
    }

    [Fact]
    public void WindowExpiry_StartsNewCount()
    {
        var throttle = new LoginThrottle();
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < LoginThrottle.MaxFailedAttempts; i++)
            throttle.RegisterFailure("user@example.com", now);

        Assert.Equal(1, throttle.RegisterFailure("user@example.com", now.AddMinutes(16)));
    }

    [Fact]
    public void LockoutStartsAtFifthFailure()
    {
        var throttle = new LoginThrottle();
        var start = DateTimeOffset.UtcNow;
        for (var i = 0; i < LoginThrottle.MaxFailedAttempts; i++)
            Assert.Equal(i + 1, throttle.RegisterFailure("user@example.com", start.AddMinutes(i)));

        Assert.Equal(LoginThrottle.MaxFailedAttempts,
            throttle.RegisterFailure("user@example.com", start.AddMinutes(18)));
        Assert.Equal(1, throttle.RegisterFailure("user@example.com", start.AddMinutes(20)));
    }

    [Fact]
    public void ManyDistinctKeys_StayBounded()
    {
        var throttle = new LoginThrottle();
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < LoginThrottle.MaxEntries + 100; i++)
            throttle.RegisterFailure($"user{i}@example.com", now);

        Assert.True(throttle.Count <= LoginThrottle.MaxEntries);
    }
}
