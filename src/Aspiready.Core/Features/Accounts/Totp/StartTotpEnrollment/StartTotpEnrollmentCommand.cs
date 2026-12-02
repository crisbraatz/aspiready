namespace Aspiready.Core.Features.Accounts.Totp.StartTotpEnrollment;

public sealed record StartTotpEnrollmentCommand(Guid AccountId, Guid GrantId);