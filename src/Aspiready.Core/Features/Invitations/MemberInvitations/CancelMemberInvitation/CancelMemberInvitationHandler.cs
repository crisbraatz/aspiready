using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations.Management;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Invitations.MemberInvitations.CancelMemberInvitation;

public static class CancelMemberInvitationHandler
{
    public static async Task<MemberInvitationResult> HandleAsync(
        CancelMemberInvitationCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        MemberInvitationOutcome? denied = await MemberInvitationRules.CheckLockedAccessAsync(platform, command.AccountId, command.OrganizationId, cancellationToken).ConfigureAwait(false);

        if (denied is not null)
        {
            return MemberInvitationResult.Rejected(denied.Value);
        }

        Invitation? invitation = await MemberInvitationRules.FindLockedAsync(platform, command.OrganizationId, command.InvitationId, cancellationToken).ConfigureAwait(false);

        if (invitation is null)
        {
            return MemberInvitationResult.Rejected(MemberInvitationOutcome.InvitationNotFound);
        }

        if (invitation.State != InvitationState.Pending)
        {
            return MemberInvitationResult.Rejected(MemberInvitationOutcome.NotPending);
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        OrganizationInvitationManagement.Revoke(invitation);

        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.InvitationRevoked, command.OrganizationId, invitation.Id, command.AccountId, clientAddressHash, now));

        return new MemberInvitationResult(MemberInvitationOutcome.Succeeded, invitation.Id);
    }
}