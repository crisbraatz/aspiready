namespace Aspiready.Core.Features.Accounts.Email.CheckEmailChangeResend;

public sealed record CheckEmailChangeResendResult(CheckEmailChangeResendOutcome Outcome, string NormalizedNewEmail, int RetryAfterSeconds)
{
    public static CheckEmailChangeResendResult NotPending { get; } = new(CheckEmailChangeResendOutcome.NotPending, string.Empty, RetryAfterSeconds: 0);

    public static CheckEmailChangeResendResult Allowed(string normalizedNewEmail)
    {
        return new CheckEmailChangeResendResult(CheckEmailChangeResendOutcome.Allowed, normalizedNewEmail, RetryAfterSeconds: 0);
    }

    public static CheckEmailChangeResendResult TooSoon(int retryAfterSeconds)
    {
        return new CheckEmailChangeResendResult(CheckEmailChangeResendOutcome.TooSoon, string.Empty, retryAfterSeconds);
    }
}