namespace Aspiready.Core.Features.Platform.Accounts.BlockAccount;

public sealed record BlockAccountCommand(Guid AccountId, Guid TargetAccountId, int? ExpectedVersion, string? ClientAddress);