namespace Aspiready.Core.Features.Accounts.Email.RequestEmailChange;

public sealed record RequestEmailChangeCommand(Guid AccountId, Guid GrantId, string? Email, string EmailHash, bool CodeDeliveryAllowed, string? ClientAddress);