namespace Aspiready.Core.Features.Platform.Accounts.UnblockAccount;

public sealed record UnblockAccountCommand(Guid AccountId, Guid TargetAccountId, int? ExpectedVersion, string? ClientAddress);