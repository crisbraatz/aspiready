namespace Aspiready.Api.Features.Accounts.Totp.StartTotpEnrollment;

/// <summary>
/// Starts the enrollment of the authenticator app.
/// </summary>
/// <param name="GrantId">The grant of the <c>totp.enable</c> ceremony.</param>
internal sealed record StartTotpEnrollmentRequest(Guid? GrantId);