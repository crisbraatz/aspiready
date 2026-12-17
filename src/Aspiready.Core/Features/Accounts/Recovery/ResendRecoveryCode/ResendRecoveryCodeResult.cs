namespace Aspiready.Core.Features.Accounts.Recovery.ResendRecoveryCode;

public sealed record ResendRecoveryCodeResult(ResendRecoveryCodeOutcome Outcome, DateTimeOffset ResendAvailableAt, DateTimeOffset ExpiresAt, int RetryAfterSeconds)
{
    public static ResendRecoveryCodeResult Invalid { get; } = new(ResendRecoveryCodeOutcome.Invalid, DateTimeOffset.MinValue, DateTimeOffset.MinValue, RetryAfterSeconds: 0);

    public static ResendRecoveryCodeResult RateLimitUnavailable { get; } = new(ResendRecoveryCodeOutcome.RateLimitUnavailable, DateTimeOffset.MinValue, DateTimeOffset.MinValue, RetryAfterSeconds: 0);

    public static ResendRecoveryCodeResult Resent(DateTimeOffset resendAvailableAt, DateTimeOffset expiresAt)
    {
        return new ResendRecoveryCodeResult(ResendRecoveryCodeOutcome.Resent, resendAvailableAt, expiresAt, RetryAfterSeconds: 0);
    }

    public static ResendRecoveryCodeResult TooSoon(int retryAfterSeconds)
    {
        return new ResendRecoveryCodeResult(ResendRecoveryCodeOutcome.TooSoon, DateTimeOffset.MinValue, DateTimeOffset.MinValue, retryAfterSeconds);
    }
}