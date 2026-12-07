namespace Aspiready.Core.Features.Accounts.Recovery.VerifyRecoveryProof;

public sealed record VerifyRecoveryProofCommand(Guid RecoveryId, Guid StateVersion, string? Code, string? RecoveryKey, string? ClientAddress);