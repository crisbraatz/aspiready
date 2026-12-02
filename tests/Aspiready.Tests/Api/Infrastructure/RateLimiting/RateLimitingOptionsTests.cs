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
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(RateLimitPolicies.TokenExchange)]
    [InlineData(RateLimitPolicies.Invitations)]
    public void EveryPolicyResolvesItsOwnSettings(string policy)
    {
        RateLimitingOptions options = new();

        Assert.Same(string.Equals(policy, RateLimitPolicies.TokenExchange, StringComparison.Ordinal) ? options.TokenExchange : options.Invitations, options.For(policy));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void UnknownPolicyIsRejected()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new RateLimitingOptions().For("unknown"));
    }
}