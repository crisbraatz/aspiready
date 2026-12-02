namespace Aspiready.Core.Features.Accounts.Totp.ConfirmTotpEnrollment;

public enum ConfirmTotpEnrollmentOutcome
{
    Enabled,
    AlreadyEnabled,
    CodeMalformed,
    CodeInvalid,
    GrantInvalid,
}