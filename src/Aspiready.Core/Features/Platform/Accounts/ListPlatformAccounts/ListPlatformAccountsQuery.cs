namespace Aspiready.Core.Features.Platform.Accounts.ListPlatformAccounts;

public sealed record ListPlatformAccountsQuery(Guid AccountId, string? Search, PlatformAccountStatusFilter Status, int Page);