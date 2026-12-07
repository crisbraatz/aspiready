namespace Aspiready.Api.Features.Accounts.Recovery.VerifyRecoveryProof;

/// <summary>
/// The two proofs of ownership: the code from the e-mail and the recovery key of the account.
/// </summary>
/// <param name="Code">The six digits from the e-mail. Spaces are ignored.</param>
/// <param name="RecoveryKey">The recovery key of the account. Case, hyphens and spaces are ignored.</param>
internal sealed record VerifyRecoveryProofRequest(string? Code, string? RecoveryKey);