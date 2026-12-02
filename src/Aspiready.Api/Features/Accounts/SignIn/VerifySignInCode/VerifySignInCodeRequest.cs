namespace Aspiready.Api.Features.Accounts.SignIn.VerifySignInCode;

/// <summary>
/// The TOTP code the person typed.
/// </summary>
/// <param name="Code">Six digits from the authenticator app. Spaces are ignored.</param>
internal sealed record VerifySignInCodeRequest(string? Code);