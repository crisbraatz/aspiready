namespace Aspiready.Api.Features.Accounts.Recovery.ConfirmRecoveryTotp;

/// <summary>
/// Confirms the new authenticator key with a code from the authenticator app.
/// </summary>
/// <param name="Code">Six digits from the authenticator app. Spaces are ignored.</param>
internal sealed record ConfirmRecoveryTotpRequest(string? Code);