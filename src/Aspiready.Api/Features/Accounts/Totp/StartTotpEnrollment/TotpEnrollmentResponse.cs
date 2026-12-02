namespace Aspiready.Api.Features.Accounts.Totp.StartTotpEnrollment;

/// <summary>
/// The new authenticator key, ready to be added to an authenticator app.
/// </summary>
/// <param name="QrCode">An <c>image/svg+xml</c> data URI with the QR code of the key. Show it in an image element.</param>
/// <param name="ManualKey">The same key in groups of four characters, for typing it by hand.</param>
/// <param name="Issuer">The name the authenticator app shows for this service.</param>
/// <param name="AccountLabel">The account name the authenticator app shows.</param>
internal sealed record TotpEnrollmentResponse(string QrCode, string ManualKey, string Issuer, string AccountLabel);