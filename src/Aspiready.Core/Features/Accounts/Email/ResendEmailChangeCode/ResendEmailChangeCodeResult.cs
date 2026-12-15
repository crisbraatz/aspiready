namespace Aspiready.Core.Features.Accounts.Email.ResendEmailChangeCode;

public sealed record ResendEmailChangeCodeResult(ResendEmailChangeCodeOutcome Outcome, DateTimeOffset ResendAvailableAt, DateTimeOffset ExpiresAt, int RetryAfterSeconds)
{
    public static ResendEmailChangeCodeResult NotPending { get; } = new(ResendEmailChangeCodeOutcome.NotPending, DateTimeOffset.MinValue, DateTimeOffset.MinValue, RetryAfterSeconds: 0);

    public static ResendEmailChangeCodeResult Resent(DateTimeOffset resendAvailableAt, DateTimeOffset expiresAt)
    {
        return new ResendEmailChangeCodeResult(ResendEmailChangeCodeOutcome.Resent, resendAvailableAt, expiresAt, RetryAfterSeconds: 0);
    }

    public static ResendEmailChangeCodeResult TooSoon(int retryAfterSeconds)
    {
        return new ResendEmailChangeCodeResult(ResendEmailChangeCodeOutcome.TooSoon, DateTimeOffset.MinValue, DateTimeOffset.MinValue, retryAfterSeconds);
    }
}