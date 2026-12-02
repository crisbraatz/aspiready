namespace Aspiready.Core.Features.Accounts.Grants.VerifyGrantPasskey;

public sealed record VerifyGrantPasskeyResult(VerifyGrantPasskeyOutcome Outcome, bool TotpRequired)
{
    public static VerifyGrantPasskeyResult Invalid { get; } = new(VerifyGrantPasskeyOutcome.Invalid, TotpRequired: false);

    public static VerifyGrantPasskeyResult CeremonyFailed { get; } = new(VerifyGrantPasskeyOutcome.CeremonyFailed, TotpRequired: false);
}