namespace Aspiready.Core.Features.Accounts.Recovery.CheckRecoveryResend;

public sealed record CheckRecoveryResendResult(CheckRecoveryResendOutcome Outcome, string EmailHash, int RetryAfterSeconds)
{
    public static CheckRecoveryResendResult Invalid { get; } = new(CheckRecoveryResendOutcome.Invalid, string.Empty, RetryAfterSeconds: 0);

    public static CheckRecoveryResendResult Allowed(string emailHash)
    {
        return new CheckRecoveryResendResult(CheckRecoveryResendOutcome.Allowed, emailHash, RetryAfterSeconds: 0);
    }

    public static CheckRecoveryResendResult TooSoon(int retryAfterSeconds)
    {
        return new CheckRecoveryResendResult(CheckRecoveryResendOutcome.TooSoon, string.Empty, retryAfterSeconds);
    }
}