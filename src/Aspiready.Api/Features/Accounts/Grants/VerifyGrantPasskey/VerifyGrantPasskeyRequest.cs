namespace Aspiready.Api.Features.Accounts.Grants.VerifyGrantPasskey;

/// <summary>
/// The passkey assertion of the grant ceremony.
/// </summary>
/// <param name="Credential">The JSON of the <c>PublicKeyCredential</c> returned by <c>navigator.credentials.get</c> (<c>toJSON()</c>).</param>
internal sealed record VerifyGrantPasskeyRequest(string Credential);