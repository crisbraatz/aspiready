namespace Aspiready.Api.Features.Accounts.Recovery.RegisterRecoveryPasskey;

/// <summary>
/// The new passkey of the account being recovered.
/// </summary>
/// <param name="Credential">The result of <c>navigator.credentials.create</c> converted with <c>toJSON()</c> and serialized as a JSON string.</param>
internal sealed record RegisterRecoveryPasskeyRequest(string Credential);