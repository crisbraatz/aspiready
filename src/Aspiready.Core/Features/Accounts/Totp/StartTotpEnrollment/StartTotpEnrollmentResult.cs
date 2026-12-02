namespace Aspiready.Core.Features.Accounts.Totp.StartTotpEnrollment;

public sealed record StartTotpEnrollmentResult(StartTotpEnrollmentOutcome Outcome, string? QrCode, string? ManualKey, string? Issuer, string? AccountLabel)
{
    public static StartTotpEnrollmentResult AlreadyEnabled { get; } = new(StartTotpEnrollmentOutcome.AlreadyEnabled, QrCode: null, ManualKey: null, Issuer: null, AccountLabel: null);

    public static StartTotpEnrollmentResult GrantInvalid { get; } = new(StartTotpEnrollmentOutcome.GrantInvalid, QrCode: null, ManualKey: null, Issuer: null, AccountLabel: null);
}