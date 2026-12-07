namespace Aspiready.Core.Features.Accounts.Recovery.VerifyRecoveryProof;

public sealed record VerifyRecoveryProofResult(
    VerifyRecoveryProofOutcome Outcome,
    int AttemptsRemaining,
    Guid RecoveryId,
    Guid StateVersion,
    DateTimeOffset ExpiresAt,
    bool TotpRequired)
{
    public static VerifyRecoveryProofResult Invalid { get; } = new(VerifyRecoveryProofOutcome.Invalid, AttemptsRemaining: 0, Guid.Empty, Guid.Empty, DateTimeOffset.MinValue, TotpRequired: false);

    public static VerifyRecoveryProofResult AttemptsExhausted { get; } = new(VerifyRecoveryProofOutcome.AttemptsExhausted, AttemptsRemaining: 0, Guid.Empty, Guid.Empty, DateTimeOffset.MinValue, TotpRequired: false);

    public static VerifyRecoveryProofResult ProofInvalid(int attemptsRemaining)
    {
        return new VerifyRecoveryProofResult(VerifyRecoveryProofOutcome.ProofInvalid, attemptsRemaining, Guid.Empty, Guid.Empty, DateTimeOffset.MinValue, TotpRequired: false);
    }

    public static VerifyRecoveryProofResult SessionOpened(Guid recoveryId, Guid stateVersion, DateTimeOffset expiresAt, bool totpRequired)
    {
        return new VerifyRecoveryProofResult(VerifyRecoveryProofOutcome.SessionOpened, AttemptsRemaining: 0, recoveryId, stateVersion, expiresAt, totpRequired);
    }
}