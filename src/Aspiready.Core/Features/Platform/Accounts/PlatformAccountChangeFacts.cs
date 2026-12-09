namespace Aspiready.Core.Features.Platform.Accounts;

public sealed record PlatformAccountChangeFacts(
    PlatformAccountChange Change,
    bool GrantProvided,
    bool TargetFound,
    bool VersionCurrent,
    bool StatusFits,
    bool IsSelf,
    bool TargetIsActiveAdministrator,
    bool OtherActiveAdministratorExists,
    bool GrantUsable)
{
    public static PlatformAccountChangeFacts NotFound(PlatformAccountChange change, bool grantProvided)
    {
        return new PlatformAccountChangeFacts(change, grantProvided, TargetFound: false, VersionCurrent: false, StatusFits: false, IsSelf: false, TargetIsActiveAdministrator: false, OtherActiveAdministratorExists: false, GrantUsable: false);
    }
}