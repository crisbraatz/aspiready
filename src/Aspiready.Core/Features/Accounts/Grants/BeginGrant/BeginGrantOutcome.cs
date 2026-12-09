namespace Aspiready.Core.Features.Accounts.Grants.BeginGrant;

public enum BeginGrantOutcome
{
    Created,
    AlreadyEnabled,
    NotEnabled,
    AccountNotFound,
    Forbidden,
}