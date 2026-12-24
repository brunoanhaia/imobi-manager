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

        Assert.Equal(Enumerable.Range(1, 20), attempts);
        Assert.True(throttle.IsLocked("user@example.com", now));
    }

    [Fact]
    public void Reset_ClearsLockout()
    {
        var throttle = new LoginThrottle();
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < LoginThrottle.MaxFailedAttempts; i++)
            throttle.RegisterFailure("user@example.com", now);

        Assert.True(throttle.IsLocked("user@example.com", now));
        throttle.Reset("user@example.com");
        Assert.False(throttle.IsLocked("user@example.com", now));
    }
}
