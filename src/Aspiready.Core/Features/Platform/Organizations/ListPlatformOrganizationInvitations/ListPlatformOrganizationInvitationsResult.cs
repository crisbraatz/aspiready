using Aspiready.Core.Features.Invitations.MemberInvitations.ListPendingMemberInvitations;

namespace Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizationInvitations;

public sealed record ListPlatformOrganizationInvitationsResult(PlatformOrganizationQueryOutcome Outcome, IReadOnlyList<PendingMemberInvitation> Items, int Page, int Total)
{
    public static ListPlatformOrganizationInvitationsResult Forbidden { get; } = new(PlatformOrganizationQueryOutcome.NotPlatformAdministrator, [], Page: 1, Total: 0);

    public static ListPlatformOrganizationInvitationsResult NotFound { get; } = new(PlatformOrganizationQueryOutcome.NotFound, [], Page: 1, Total: 0);
}