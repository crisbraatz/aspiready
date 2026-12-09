namespace Aspiready.Core.Features.Invitations.Acceptance;

public sealed record InvitationAccessResult(InvitationAccessOutcome Outcome, InvitationSummary? Summary, string? TokenHash)
{
    public static InvitationAccessResult Invalid { get; } = new(InvitationAccessOutcome.Invalid, Summary: null, TokenHash: null);

    public static InvitationAccessResult Expired { get; } = new(InvitationAccessOutcome.Expired, Summary: null, TokenHash: null);

    public static InvitationAccessResult Valid(Invitation invitation, string? organizationName = null, bool accountExists = false)
    {
        ArgumentNullException.ThrowIfNull(invitation);

        return new InvitationAccessResult(
            InvitationAccessOutcome.Valid,
            new InvitationSummary(invitation.Id, invitation.Email, invitation.ExpiresAt, invitation.Language, invitation.Kind, invitation.OrganizationId, organizationName, accountExists, invitation.OrganizationRole),
            invitation.TokenHash);
    }
}