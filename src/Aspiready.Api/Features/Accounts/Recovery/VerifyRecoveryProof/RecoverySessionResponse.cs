namespace Aspiready.Api.Features.Accounts.Recovery.VerifyRecoveryProof;

/// <summary>
/// The recovery session that the accepted proof opened.
/// </summary>
/// <param name="TotpRequired">Whether the account has TOTP enabled, so a new authenticator secret must be set up before completing.</param>
/// <param name="ExpiresAt">When the recovery session expires.</param>
internal sealed record RecoverySessionResponse(bool TotpRequired, DateTimeOffset ExpiresAt);