using Aspiready.Api.Features.Platform.Organizations.GetPlatformOrganization;
using Aspiready.Core.Features.Platform.Organizations;
using Aspiready.Core.Features.Platform.Organizations.GetPlatformOrganization;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Platform.Organizations;

internal static class PlatformOrganizationAfterChange
{
    public static async Task<Results<Ok<PlatformOrganizationDetailResponse>, ProblemHttpResult>> LoadAsync(IMessageBus bus, Guid viewerAccountId, Guid organizationId, CancellationToken cancellationToken)
    {
        GetPlatformOrganizationResult result = await bus.InvokeAsync<GetPlatformOrganizationResult>(new GetPlatformOrganizationQuery(viewerAccountId, organizationId), cancellationToken).ConfigureAwait(false);

        return result is { Outcome: PlatformOrganizationQueryOutcome.Found, Detail: { } detail }
            ? TypedResults.Ok(PlatformOrganizationDetailResponses.ToResponse(detail))
            : PlatformOrganizationQueryProblems.ToProblem(result.Outcome);
    }
}