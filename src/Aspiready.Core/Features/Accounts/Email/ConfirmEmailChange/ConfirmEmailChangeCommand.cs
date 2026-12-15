namespace Aspiready.Core.Features.Accounts.Email.ConfirmEmailChange;

public sealed record ConfirmEmailChangeCommand(Guid AccountId, string? Code, string? ClientAddress);