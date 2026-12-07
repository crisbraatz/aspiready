using Aspiready.Core.Features.Accounts.Recovery;

namespace Aspiready.Tests.Features.Accounts.Recovery;

public sealed class ResendRuleTests
{
    private static readonly DateTimeOffset RequestedAt = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, false)]
    [InlineData(59, false)]
    [InlineData(60, true)]
    [InlineData(300, true)]
    [Trait("Category", "Unit")]
    public void AResendIsAllowedOnceTheIntervalHasPassed(int secondsLater, bool expected)
    {
        Assert.Equal(expected, AccountRecovery.CanResend(RequestedAt, RequestedAt.AddSeconds(secondsLater)));
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(10, 50)]
    [InlineData(59, 1)]
    [InlineData(300, 1)]
    [Trait("Category", "Unit")]
    public void TheWaitIsRoundedUpAndNeverBelowOneSecond(int secondsLater, int expected)
    {
        Assert.Equal(expected, AccountRecovery.SecondsUntilResend(RequestedAt, RequestedAt.AddSeconds(secondsLater)));
    }
}