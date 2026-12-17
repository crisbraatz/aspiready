namespace Aspiready.Core.Features.Accounts.Recovery.ResendRecoveryCode;

public enum ResendRecoveryCodeOutcome
{
    Resent,
    TooSoon,
    Invalid,
    RateLimitUnavailable,
}