namespace Aspiready.Core.Features.Accounts.Totp.ConfirmTotpEnrollment;

public sealed record ConfirmTotpEnrollmentCommand(Guid AccountId, Guid GrantId, string? Code, string? ClientAddress);