namespace Aspiready.Core.Features.Platform.Accounts.GetPlatformAccount;

public sealed record GetPlatformAccountQuery(Guid AccountId, Guid TargetAccountId);