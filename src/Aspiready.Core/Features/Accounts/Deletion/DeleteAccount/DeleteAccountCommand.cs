namespace Aspiready.Core.Features.Accounts.Deletion.DeleteAccount;

public sealed record DeleteAccountCommand(Guid AccountId, Guid GrantId, string? Email, string? ClientAddress);