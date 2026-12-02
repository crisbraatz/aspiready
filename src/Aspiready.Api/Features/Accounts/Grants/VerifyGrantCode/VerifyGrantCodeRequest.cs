namespace Aspiready.Api.Features.Accounts.Grants.VerifyGrantCode;

/// <summary>
/// The TOTP code of the grant ceremony.
/// </summary>
/// <param name="Code">Six digits from the authenticator app. Spaces are ignored.</param>
internal sealed record VerifyGrantCodeRequest(string? Code);