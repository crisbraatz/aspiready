namespace Aspiready.Api.Features.Accounts.SignIn.SignInWithPasskey;

/// <summary>
/// The next step after a successful passkey assertion.
/// </summary>
/// <param name="TotpRequired"><c>true</c> when no session exists yet and a 6-digit code must be sent to the challenge endpoint; <c>false</c> when the session cookie is set.</param>
/// <param name="Language">The language of the account (the configured language in single-language installations): <c>en</c>, <c>pt-BR</c> or <c>es</c>. Null while a code is still required.</param>
/// <param name="Appearance">Either <c>System</c>, <c>Light</c> or <c>Dark</c>. Null while a code is still required.</param>
internal sealed record SignInResponse(bool TotpRequired, string? Language, string? Appearance);