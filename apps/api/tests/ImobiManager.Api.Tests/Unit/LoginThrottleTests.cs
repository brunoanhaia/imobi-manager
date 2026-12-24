using ImobiManager.Api.Auth;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class LoginThrottleTests
{
    private static LoginThrottle NewThrottle() => new(new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public void LocksOut_AfterMaxFailures()
    {
        var throttle = NewThrottle();
        for (var i = 0; i < LoginThrottle.MaxFailures; i++)
        {
            Assert.False(throttle.IsLockedOut("user@example.com"));
            throttle.RegisterFailure("user@example.com");
        }

        Assert.True(throttle.IsLockedOut("user@example.com"));
    }

    [Fact]
    public void Reset_UnlocksAccount()
    {
        var throttle = NewThrottle();
        for (var i = 0; i < LoginThrottle.MaxFailures; i++) throttle.RegisterFailure("user@example.com");

        throttle.Reset("user@example.com");

        Assert.False(throttle.IsLockedOut("user@example.com"));
    }

    [Fact]
    public void Failures_AreScopedPerEmail()
    {
        var throttle = NewThrottle();
        for (var i = 0; i < LoginThrottle.MaxFailures; i++) throttle.RegisterFailure("user@example.com");

        Assert.True(throttle.IsLockedOut("user@example.com"));
        Assert.False(throttle.IsLockedOut("other@example.com"));
    }
}
