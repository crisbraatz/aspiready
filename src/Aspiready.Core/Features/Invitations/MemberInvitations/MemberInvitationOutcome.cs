namespace Aspiready.Core.Features.Invitations.MemberInvitations;

public enum MemberInvitationOutcome
{
    Succeeded,
    OrganizationNotFound,
    Forbidden,
    InvitationNotFound,
    NotPending,
    AlreadyPending,
    AlreadyMember,
}