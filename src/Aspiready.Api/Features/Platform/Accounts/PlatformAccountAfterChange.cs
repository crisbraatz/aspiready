using Aspiready.Core.Features.Platform.Accounts;
using Aspiready.Core.Features.Platform.Accounts.GetPlatformAccount;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Platform.Accounts;

internal static class PlatformAccountAfterChange
{
    public static async Task<Results<Ok<PlatformAccountDetailResponse>, ProblemHttpResult>> LoadAsync(IMessageBus bus, Guid viewerAccountId, Guid accountId, CancellationToken cancellationToken)
    {
        GetPlatformAccountResult result = await bus.InvokeAsync<GetPlatformAccountResult>(new GetPlatformAccountQuery(viewerAccountId, accountId), cancellationToken).ConfigureAwait(false);

        return result is { Outcome: PlatformAccountQueryOutcome.Found, Detail: { } detail }
            ? TypedResults.Ok(PlatformAccountDetailResponses.ToResponse(detail))
            : PlatformAccountQueryProblems.ToProblem(result.Outcome);
    }
}