using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Organizations.Members;
using Aspiready.Core.Features.Organizations.Members.GetMember;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Organizations.Members;

internal static class MemberDetailAfterChange
{
    public static async Task<Results<Ok<MemberDetailResponse>, ProblemHttpResult>> LoadAsync(IMessageBus bus, Guid viewerAccountId, Guid organizationId, Guid memberAccountId, CancellationToken cancellationToken)
    {
        MemberDetailResult detail = await bus.InvokeAsync<MemberDetailResult>(new GetMemberQuery(viewerAccountId, organizationId, memberAccountId), cancellationToken).ConfigureAwait(false);

        return detail.Outcome == MemberQueryOutcome.Found
            ? TypedResults.Ok(MemberResponses.ToResponse(detail))
            : ApiProblems.MembershipNotFound();
    }
}