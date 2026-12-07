namespace Aspiready.Core.Features.Accounts.Recovery.GetRecovery;

public sealed record GetRecoveryResult(
    GetRecoveryOutcome Outcome,
    RecoveryStage Stage,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? ResendAvailableAt,
    int? AttemptsRemaining,
    bool? PasskeyRegistered,
    bool? TotpRequired,
    bool? TotpConfirmed,
    string? EmailHash)
{
    public static GetRecoveryResult Invalid { get; } = new(
        GetRecoveryOutcome.Invalid,
        RecoveryStage.ProofPending,
        DateTimeOffset.MinValue,
        ResendAvailableAt: null,
        AttemptsRemaining: null,
        PasskeyRegistered: null,
        TotpRequired: null,
        TotpConfirmed: null,
        EmailHash: null);
}