namespace Aspiready.Api.Features.Accounts.SignIn.VerifySignInCode;

/// <summary>
/// The preferences of the account that just signed in.
/// </summary>
/// <param name="Language">The language of the account (the configured language in single-language installations): <c>en</c>, <c>pt-BR</c> or <c>es</c>.</param>
/// <param name="Appearance">Either <c>System</c>, <c>Light</c> or <c>Dark</c>.</param>
internal sealed record VerifySignInCodeResponse(string Language, string Appearance);