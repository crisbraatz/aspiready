namespace Aspiready.Api.Features.Accounts.SignIn.SignInWithPasskey;

/// <summary>
/// The passkey assertion the browser produced.
/// </summary>
/// <param name="Credential">The JSON of the <c>PublicKeyCredential</c> returned by <c>navigator.credentials.get</c> (<c>toJSON()</c>).</param>
internal sealed record SignInWithPasskeyRequest(string Credential);