namespace Aspiready.Api.Features.Accounts.Email.ConfirmEmailChange;

/// <summary>
/// The code sent to the new address.
/// </summary>
/// <param name="Code">The 6-digit code; spaces are ignored.</param>
internal sealed record ConfirmEmailChangeRequest(string? Code);