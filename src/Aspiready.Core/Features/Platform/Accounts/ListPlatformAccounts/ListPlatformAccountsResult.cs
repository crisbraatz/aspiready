namespace Aspiready.Core.Features.Platform.Accounts.ListPlatformAccounts;

public sealed record ListPlatformAccountsResult(ListPlatformAccountsOutcome Outcome, IReadOnlyList<PlatformAccountSummary> Items, int Page, int Total)
{
    public static ListPlatformAccountsResult Forbidden { get; } = new(ListPlatformAccountsOutcome.NotPlatformAdministrator, [], Page: 1, Total: 0);
}