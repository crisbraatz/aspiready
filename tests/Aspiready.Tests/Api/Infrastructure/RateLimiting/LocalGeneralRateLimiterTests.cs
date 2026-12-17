extern alias ApiAssembly;

using ApiAssembly::Aspiready.Api.Infrastructure.RateLimiting;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

public sealed class LocalGeneralRateLimiterTests
{
    private static readonly RateLimitPolicyOptions ThreePerMinute = new() { PermitLimit = 3, Window = TimeSpan.FromMinutes(1) };

    [Fact]
    [Trait("Category", "Unit")]
    public void RequestsBeyondThePermitLimitAreRejectedWithARetryAfterInsideTheWindow()
    {
        using LocalGeneralRateLimiter limiter = new();

        RateLimitDecision[] decisions = [.. Enumerable.Range(0, 4).Select(_ => limiter.Acquire("general-anonymous", "203.0.113.1", ThreePerMinute))];

        Assert.Equal([true, true, true, false], decisions.Select(decision => decision.Allowed));
        Assert.InRange(decisions[3].RetryAfterSeconds, 1, 60);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void PartitionsAndPoliciesHaveSeparateCounters()
    {
        using LocalGeneralRateLimiter limiter = new();
        RateLimitPolicyOptions one = new() { PermitLimit = 1, Window = TimeSpan.FromMinutes(1) };

        Assert.True(limiter.Acquire("general-anonymous", "203.0.113.1", one).Allowed);
        Assert.False(limiter.Acquire("general-anonymous", "203.0.113.1", one).Allowed);
        Assert.True(limiter.Acquire("general-anonymous", "203.0.113.2", one).Allowed);
        Assert.True(limiter.Acquire("general-ceiling", "203.0.113.1", one).Allowed);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task TheWindowRenewsAfterItsDuration()
    {
        using LocalGeneralRateLimiter limiter = new();
        RateLimitPolicyOptions shortWindow = new() { PermitLimit = 1, Window = TimeSpan.FromMilliseconds(300) };

        Assert.True(limiter.Acquire("general-account", "account", shortWindow).Allowed);
        Assert.False(limiter.Acquire("general-account", "account", shortWindow).Allowed);

        await Task.Delay(TimeSpan.FromMilliseconds(700), TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.True(limiter.Acquire("general-account", "account", shortWindow).Allowed);
    }
}