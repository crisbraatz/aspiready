namespace Aspiready.Api.Features.Accounts.SignIn.SignInWithPasskey;

/// <summary>
/// The next step after a successful passkey assertion.
/// </summary>
/// <param name="TotpRequired"><c>true</c> when no session exists yet and a 6-digit code must be sent to the challenge endpoint; <c>false</c> when the session cookie is set.</param>
internal sealed record SignInResponse(bool TotpRequired);