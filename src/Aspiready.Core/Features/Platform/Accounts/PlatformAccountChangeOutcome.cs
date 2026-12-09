namespace Aspiready.Core.Features.Platform.Accounts;

public enum PlatformAccountChangeOutcome
{
    Succeeded,
    Forbidden,
    GrantRequired,
    AccountNotFound,
    VersionMismatch,
    Self,
    LastPlatformAdministrator,
    GrantInvalid,
}