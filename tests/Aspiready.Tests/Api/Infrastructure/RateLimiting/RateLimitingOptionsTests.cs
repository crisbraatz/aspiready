extern alias ApiAssembly;

using ApiAssembly::Aspiready.Api.Infrastructure.RateLimiting;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

public sealed class RateLimitingOptionsTests
{
    [Fact]
    [Trait("Category", "Unit")]
    public void DefaultsAreTenExchangesAndThirtyOtherRequestsEveryFifteenMinutes()
    {
        RateLimitingOptions options = new();

        Assert.Equal(10, options.TokenExchange.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.TokenExchange.Window);
        Assert.Equal(30, options.Invitations.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.Invitations.Window);
        Assert.Equal(30, options.SignIn.PermitLimit);
        Assert.Equal(10, options.TotpVerification.PermitLimit);
        Assert.Equal(20, options.Grants.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.SignIn.Window);
        Assert.Equal(TimeSpan.FromMinutes(15), options.TotpVerification.Window);
        Assert.Equal(TimeSpan.FromMinutes(15), options.Grants.Window);
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(RateLimitPolicies.TokenExchange)]
    [InlineData(RateLimitPolicies.Invitations)]
    [InlineData(RateLimitPolicies.SignIn)]
    [InlineData(RateLimitPolicies.TotpVerification)]
    [InlineData(RateLimitPolicies.Grants)]
    public void EveryPolicyResolvesItsOwnSettings(string policy)
    {
        RateLimitingOptions options = new();
        Dictionary<string, RateLimitPolicyOptions> expected = new(StringComparer.Ordinal)
        {
            [RateLimitPolicies.TokenExchange] = options.TokenExchange,
            [RateLimitPolicies.Invitations] = options.Invitations,
            [RateLimitPolicies.SignIn] = options.SignIn,
            [RateLimitPolicies.TotpVerification] = options.TotpVerification,
            [RateLimitPolicies.Grants] = options.Grants,
        };

        Assert.Same(expected[policy], options.For(policy));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void UnknownPolicyIsRejected()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new RateLimitingOptions().For("unknown"));
    }
}