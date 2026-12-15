using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Paging;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Platform.Accounts.ListPlatformAccounts;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Platform.Accounts.ListPlatformAccounts;

internal static class ListPlatformAccountsEndpoint
{
    private const string StatusField = "status";

    public static RouteGroupBuilder MapListPlatformAccounts(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet(string.Empty, Handle)
            .WithName("ListPlatformAccounts")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return group;
    }

    /// <summary>
    /// Lists the accounts of the installation.
    /// </summary>
    /// <remarks>
    /// Only platform administrators can list accounts, 20 per page ordered by name. The search matches the name or the e-mail address by a case-insensitive contains, and the status filter keeps all, active or blocked accounts. Deleted accounts never appear. A page beyond the last returns the last page.
    /// The response is never stored by caches.
    /// </remarks>
    /// <param name="search">The text to look for in the name or the e-mail address, up to 100 characters.</param>
    /// <param name="status">Either <c>all</c> (the default), <c>active</c>, or <c>blocked</c>.</param>
    /// <param name="page">The page number, starting at 1. Smaller values count as 1.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The requested page.</response>
    /// <response code="400">The status filter is unknown (code <c>validation.failed</c>) or the search is longer than 100 characters (code <c>platform.search.tooLong</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not an active platform administrator (code <c>authorization.forbidden</c>).</response>
    internal static async Task<Results<Ok<PlatformAccountsResponse>, ProblemHttpResult>> Handle(
        string? search,
        string? status,
        int? page,
        IMessageBus bus,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        PlatformAccountStatusFilter? filter = ParseStatus(status);

        if (filter is null)
        {
            Dictionary<string, string[]> errors = new(StringComparer.Ordinal) { [StatusField] = [ProblemCodes.Validation] };

            return ApiProblems.Validation(errors);
        }

        ListPlatformAccountsQuery query = new(session.AccountId, search, filter.Value, page ?? 1);
        ListPlatformAccountsResult result = await bus.InvokeAsync<ListPlatformAccountsResult>(query, cancellationToken).ConfigureAwait(false);

        if (result.Outcome == ListPlatformAccountsOutcome.NotPlatformAdministrator)
        {
            return ApiProblems.Forbidden();
        }

        PlatformAccountResponse[] items = [.. result.Items.Select(ToResponse)];

        return TypedResults.Ok(new PlatformAccountsResponse(items, result.Page, ListPaging.PageSize, result.Total));
    }

    private static PlatformAccountStatusFilter? ParseStatus(string? status)
    {
        return status switch
        {
            null or "" or "all" => PlatformAccountStatusFilter.All,
            "active" => PlatformAccountStatusFilter.Active,
            "blocked" => PlatformAccountStatusFilter.Blocked,
            _ => null,
        };
    }

    private static PlatformAccountResponse ToResponse(PlatformAccountSummary summary)
    {
        return new PlatformAccountResponse(summary.AccountId, summary.Name, summary.Email, AccountStatuses.ToText(summary.Status), summary.CreatedAt, summary.LastAccessAt, summary.PhotoVersion);
    }
}