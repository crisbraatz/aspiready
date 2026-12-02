using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Invitations.Acceptance;
using Aspiready.Core.Features.Invitations.Acceptance.GetCurrentInvitation;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.Acceptance;

internal static class CurrentInvitation
{
    public static async Task<InvitationAccessResult> LoadAsync(IMessageBus bus, InvitationAcceptanceState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(state);

        return await bus
            .InvokeAsync<InvitationAccessResult>(new GetCurrentInvitationQuery(state.InvitationId, state.TokenHash), cancellationToken)
            .ConfigureAwait(false);
    }

    public static ProblemHttpResult? ToProblem(InvitationAccessResult access)
    {
        ArgumentNullException.ThrowIfNull(access);

        return access.Outcome == InvitationAccessOutcome.Valid
            ? null
            : access.Outcome == InvitationAccessOutcome.Expired ? ApiProblems.InvitationExpired() : ApiProblems.InvitationInvalid();
    }
}