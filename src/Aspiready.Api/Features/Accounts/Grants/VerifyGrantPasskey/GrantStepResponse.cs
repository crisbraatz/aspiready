namespace Aspiready.Api.Features.Accounts.Grants.VerifyGrantPasskey;

/// <summary>
/// The next step of a grant after the passkey was verified.
/// </summary>
/// <param name="TotpRequired"><c>true</c> when a TOTP code must still be sent to the code endpoint; <c>false</c> when the grant is ready to use.</param>
internal sealed record GrantStepResponse(bool TotpRequired);