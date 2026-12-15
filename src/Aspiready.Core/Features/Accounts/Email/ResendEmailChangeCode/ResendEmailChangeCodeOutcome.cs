namespace Aspiready.Core.Features.Accounts.Email.ResendEmailChangeCode;

public enum ResendEmailChangeCodeOutcome
{
    Resent,
    TooSoon,
    NotPending,
}