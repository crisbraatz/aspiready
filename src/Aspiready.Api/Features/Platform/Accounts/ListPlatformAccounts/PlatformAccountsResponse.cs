namespace Aspiready.Api.Features.Platform.Accounts.ListPlatformAccounts;

/// <summary>
/// One page of accounts, ordered by name.
/// </summary>
/// <param name="Items">The accounts of the page.</param>
/// <param name="Page">The page number, starting at 1.</param>
/// <param name="PageSize">The number of accounts per page, always 20.</param>
/// <param name="Total">The number of accounts that match the search and the status filter.</param>
internal sealed record PlatformAccountsResponse(IReadOnlyList<PlatformAccountResponse> Items, int Page, int PageSize, int Total);