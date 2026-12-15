namespace Aspiready.Core.Features.Accounts.Email.ResendEmailChangeCode;

public sealed record ResendEmailChangeCodeCommand(Guid AccountId, bool CodeDeliveryAllowed);