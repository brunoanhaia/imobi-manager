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
    public void IsLocked_IsScopedToKey_AndExpires()
    {
        var throttle = new LoginThrottle();
        var now = DateTimeOffset.UtcNow;
        var key = LoginThrottle.Key("user@example.com", "203.0.113.10");
        var otherIp = LoginThrottle.Key("user@example.com", "203.0.113.11");

        for (var i = 0; i < LoginThrottle.MaxFailedAttempts; i++)
            throttle.RegisterFailure(key, now);

        Assert.True(throttle.IsLocked(key, now));
        Assert.False(throttle.IsLocked(otherIp, now));
        Assert.False(throttle.IsLocked(key, now.AddMinutes(16)));
    }

    [Fact]
    public void Key_NormalizesMappedIpv4_AndFallsBackToAnon()
    {
        Assert.Equal("user@example.com|203.0.113.10",
            LoginThrottle.Key("user@example.com", "::ffff:203.0.113.10"));
        Assert.Equal("user@example.com|anon", LoginThrottle.Key("user@example.com", null));
    }

    [Fact]
    public void ResetAccount_ClearsAllIpsForAccount()
    {
        var throttle = new LoginThrottle();
        var now = DateTimeOffset.UtcNow;
        var key1 = LoginThrottle.Key("user@example.com", "203.0.113.10");
        var key2 = LoginThrottle.Key("user@example.com", "203.0.113.11");
        for (var i = 0; i < LoginThrottle.MaxFailedAttempts; i++)
        {
            throttle.RegisterFailure(key1, now);
            throttle.RegisterFailure(key2, now);
        }

        throttle.ResetAccount("user@example.com");

        Assert.False(throttle.IsLocked(key1, now));
        Assert.False(throttle.IsLocked(key2, now));
        Assert.Equal(1, throttle.RegisterFailure(key1, now));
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

    [Fact]
    public void InFlightAttempt_AfterReset_StartsFreshState()
    {
        var throttle = new LoginThrottle();
        var now = DateTimeOffset.UtcNow;
        var key = LoginThrottle.Key("user@example.com", "203.0.113.10");

        Assert.True(throttle.TryBeginAttempt(key, now));
        throttle.Reset(key);
        Assert.Equal(1, throttle.RegisterFailure(key, now));
        Assert.False(throttle.IsLocked(key, now));
    }

    [Fact]
    public void BurstOfAttempts_StopsAtThreshold()
    {
        var throttle = new LoginThrottle();
        var now = DateTimeOffset.UtcNow;
        var key = LoginThrottle.Key("user@example.com", "203.0.113.10");
        var begun = 0;

        Parallel.For(0, 20, _ =>
        {
            if (!throttle.TryBeginAttempt(key, now)) return;
            Interlocked.Increment(ref begun);
            throttle.RegisterFailure(key, now);
        });

        Assert.Equal(LoginThrottle.MaxFailedAttempts, begun);
        Assert.True(throttle.IsLocked(key, now));
    }

    [Fact]
    public void ExpiryPrune_RetainsActiveLockout()
    {
        var throttle = new LoginThrottle();
        var start = DateTimeOffset.UtcNow;
        for (var i = 0; i < LoginThrottle.MaxEntries - 1; i++)
            throttle.RegisterFailure($"filler{i}@example.com", start.AddMinutes(16));

        var key = LoginThrottle.Key("user@example.com", "203.0.113.10");
        for (var i = 0; i < LoginThrottle.MaxFailedAttempts; i++)
            throttle.RegisterFailure(key, start.AddMinutes(i)); // locked until start+19, old window ended at start+15

        throttle.RegisterFailure("trigger@example.com", start.AddMinutes(16));

        Assert.True(throttle.IsLocked(key, start.AddMinutes(16)));
    }
}
