namespace Aspiready.Core.Features.Invitations.Acceptance;

public static class InvitationAccess
{
    public static InvitationAccessOutcome Evaluate(Invitation? invitation, bool administratorExists, DateTimeOffset now)
    {
        return invitation is null || administratorExists || invitation.Kind != InvitationKind.Installer
            ? InvitationAccessOutcome.Invalid
            : invitation.State switch
            {
                InvitationState.Pending => invitation.ExpiresAt > now ? InvitationAccessOutcome.Valid : InvitationAccessOutcome.Expired,
                InvitationState.Expired => InvitationAccessOutcome.Expired,
                InvitationState.Accepted or InvitationState.Revoked => InvitationAccessOutcome.Invalid,
                _ => InvitationAccessOutcome.Invalid,
            };
    }

    public static InvitationAccessResult ToResult(Invitation? invitation, bool administratorExists, DateTimeOffset now)
    {
        InvitationAccessOutcome outcome = Evaluate(invitation, administratorExists, now);

        return outcome switch
        {
            InvitationAccessOutcome.Valid => InvitationAccessResult.Valid(invitation!),
            InvitationAccessOutcome.Expired => InvitationAccessResult.Expired,
            InvitationAccessOutcome.Invalid => InvitationAccessResult.Invalid,
            _ => InvitationAccessResult.Invalid,
        };
    }
}