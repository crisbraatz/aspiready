namespace Aspiready.Core.Features.Platform.Accounts;

public static class PlatformAccountChangeDecision
{
    public static PlatformAccountChangeOutcome Decide(PlatformAccountChangeFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);

        bool needsGrant = NeedsGrant(facts.Change);

        (bool Fails, PlatformAccountChangeOutcome Outcome)[] checks =
        [
            (needsGrant && !facts.GrantProvided, PlatformAccountChangeOutcome.GrantRequired),
            (!facts.TargetFound, PlatformAccountChangeOutcome.AccountNotFound),
            (!facts.VersionCurrent, PlatformAccountChangeOutcome.VersionMismatch),
            (facts.IsSelf, PlatformAccountChangeOutcome.Self),
            (!facts.StatusFits, PlatformAccountChangeOutcome.VersionMismatch),
            (LosesAdministrator(facts) && !facts.OtherActiveAdministratorExists, PlatformAccountChangeOutcome.LastPlatformAdministrator),
            (needsGrant && !facts.GrantUsable, PlatformAccountChangeOutcome.GrantInvalid),
        ];

        foreach ((bool fails, PlatformAccountChangeOutcome outcome) in checks)
        {
            if (fails)
            {
                return outcome;
            }
        }

        return PlatformAccountChangeOutcome.Succeeded;
    }

    public static bool NeedsGrant(PlatformAccountChange change)
    {
        return change is PlatformAccountChange.GrantAdministrator or PlatformAccountChange.RevokeAdministrator;
    }

    private static bool LosesAdministrator(PlatformAccountChangeFacts facts)
    {
        return facts.TargetIsActiveAdministrator && facts.Change is PlatformAccountChange.Block or PlatformAccountChange.RevokeAdministrator;
    }
}