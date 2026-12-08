using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Invitations.Acceptance;

namespace Aspiready.Api.Features.Invitations.Acceptance;

internal static class InvitationSummaryResponses
{
    public static InvitationSummaryResponse From(InvitationSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);

        string kind = summary.Kind == InvitationKind.Organization ? "organization" : "installer";

        return new InvitationSummaryResponse(summary.Email, summary.ExpiresAt, kind, summary.OrganizationName, summary.AccountExists);
    }
}