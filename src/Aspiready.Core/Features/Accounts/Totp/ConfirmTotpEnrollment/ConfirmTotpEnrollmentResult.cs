namespace Aspiready.Core.Features.Accounts.Totp.ConfirmTotpEnrollment;

public sealed record ConfirmTotpEnrollmentResult(ConfirmTotpEnrollmentOutcome Outcome)
{
    public static ConfirmTotpEnrollmentResult Enabled { get; } = new(ConfirmTotpEnrollmentOutcome.Enabled);

    public static ConfirmTotpEnrollmentResult AlreadyEnabled { get; } = new(ConfirmTotpEnrollmentOutcome.AlreadyEnabled);

    public static ConfirmTotpEnrollmentResult CodeMalformed { get; } = new(ConfirmTotpEnrollmentOutcome.CodeMalformed);

    public static ConfirmTotpEnrollmentResult CodeInvalid { get; } = new(ConfirmTotpEnrollmentOutcome.CodeInvalid);

    public static ConfirmTotpEnrollmentResult GrantInvalid { get; } = new(ConfirmTotpEnrollmentOutcome.GrantInvalid);
}