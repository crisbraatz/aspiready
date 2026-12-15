using Aspiready.Core.Common.Paging;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Platform.Accounts.ListPlatformAccounts;

public static class ListPlatformAccountsHandler
{
    private const string LikeEscape = "\\";

    public static async Task<ListPlatformAccountsResult> HandleAsync(ListPlatformAccountsQuery query, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);

        if (!await PlatformAccess.IsActiveAdministratorAsync(platform, query.AccountId, cancellationToken).ConfigureAwait(false))
        {
            return ListPlatformAccountsResult.Forbidden;
        }

        IQueryable<Account> accounts = Filter(platform.Users.AsNoTracking(), query);
        int total = await accounts.CountAsync(cancellationToken).ConfigureAwait(false);
        int page = ListPaging.ClampToLastPage(query.Page, total);

        PlatformAccountSummary[] items = await accounts
            .OrderBy(account => account.Name)
            .ThenBy(account => account.Id)
            .Skip((page - 1) * ListPaging.PageSize)
            .Take(ListPaging.PageSize)
            .Select(account => new PlatformAccountSummary(account.Id, account.Name, account.Email ?? string.Empty, account.Status, account.CreatedAt, account.LastAccessAt, account.PhotoObjectId))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        return new ListPlatformAccountsResult(ListPlatformAccountsOutcome.Listed, items, page, total);
    }

    private static IQueryable<Account> Filter(IQueryable<Account> accounts, ListPlatformAccountsQuery query)
    {
        IQueryable<Account> existing = accounts.Where(account => account.Status != AccountStatus.Deleted);

        IQueryable<Account> filtered = query.Status switch
        {
            PlatformAccountStatusFilter.Active => existing.Where(account => account.Status == AccountStatus.Active),
            PlatformAccountStatusFilter.Blocked => existing.Where(account => account.Status == AccountStatus.Blocked),
            PlatformAccountStatusFilter.All => existing,
            _ => throw new ArgumentOutOfRangeException(nameof(query), query.Status, "Unknown account status filter."),
        };

        string term = (query.Search ?? string.Empty).Trim();

        if (term.Length == 0)
        {
            return filtered;
        }

        string pattern = $"%{EscapeLike(term)}%";

        return filtered.Where(account => EF.Functions.ILike(account.Name, pattern, LikeEscape) || (account.Email != null && EF.Functions.ILike(account.Email, pattern, LikeEscape)));
    }

    private static string EscapeLike(string term)
    {
        return term
            .Replace(LikeEscape, LikeEscape + LikeEscape, StringComparison.Ordinal)
            .Replace("%", LikeEscape + "%", StringComparison.Ordinal)
            .Replace("_", LikeEscape + "_", StringComparison.Ordinal);
    }
}