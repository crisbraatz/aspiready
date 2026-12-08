using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Invitations.Management;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Invitations.Management;

internal static class InvitationManagementProblems
{
    public static Results<NoContent, ProblemHttpResult> ToResponse(InvitationManagementOutcome outcome)
    {
        return outcome switch
        {
            InvitationManagementOutcome.Succeeded => TypedResults.NoContent(),
            InvitationManagementOutcome.NotPlatformAdministrator => ApiProblems.Forbidden(),
            InvitationManagementOutcome.OrganizationNotFound => ApiProblems.OrganizationNotFound(),
            InvitationManagementOutcome.NotPending => ApiProblems.InvitationNotPending(),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown invitation management outcome."),
        };
    }
}