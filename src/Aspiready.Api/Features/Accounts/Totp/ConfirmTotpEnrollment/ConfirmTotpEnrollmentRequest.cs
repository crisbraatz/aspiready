namespace Aspiready.Api.Features.Accounts.Totp.ConfirmTotpEnrollment;

/// <summary>
/// Confirms the enrollment with a code from the authenticator app.
/// </summary>
/// <param name="GrantId">The grant of the <c>totp.enable</c> ceremony.</param>
/// <param name="Code">Six digits from the authenticator app. Spaces are ignored.</param>
internal sealed record ConfirmTotpEnrollmentRequest(Guid? GrantId, string? Code);