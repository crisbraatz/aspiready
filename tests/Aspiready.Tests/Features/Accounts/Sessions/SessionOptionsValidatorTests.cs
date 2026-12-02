using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Features.Accounts.Sessions;

[Trait("Category", "Unit")]
public sealed class SessionOptionsValidatorTests
{
    private readonly SessionOptionsValidator _validator = new();

    [Fact]
    public void DefaultsAreEightHoursIdleAndTwentyFourHoursAbsoluteAndValid()
    {
        SessionOptions options = new();

        ValidateOptionsResult result = _validator.Validate(name: null, options);

        Assert.Equal(TimeSpan.FromHours(8), options.IdleTimeout);
        Assert.Equal(TimeSpan.FromHours(24), options.AbsoluteLifetime);
        Assert.True(result.Succeeded);
    }

    [Fact]
    public void AnAbsoluteLifetimeEqualToTheIdleTimeoutIsValid()
    {
        SessionOptions options = new() { IdleTimeout = TimeSpan.FromHours(2), AbsoluteLifetime = TimeSpan.FromHours(2) };

        Assert.True(_validator.Validate(name: null, options).Succeeded);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void ANonPositiveIdleTimeoutIsReportedByKey(int minutes)
    {
        SessionOptions options = new() { IdleTimeout = TimeSpan.FromMinutes(minutes) };

        ValidateOptionsResult result = _validator.Validate(name: null, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("Sessions__IdleTimeout", StringComparison.Ordinal));
    }

    [Fact]
    public void AnAbsoluteLifetimeShorterThanTheIdleTimeoutIsReportedByKey()
    {
        SessionOptions options = new() { IdleTimeout = TimeSpan.FromHours(8), AbsoluteLifetime = TimeSpan.FromHours(1) };

        ValidateOptionsResult result = _validator.Validate(name: null, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("Sessions__AbsoluteLifetime", StringComparison.Ordinal));
    }
}