using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Invitations.MemberInvitations.InviteMember;

public static class InviteMemberHandler
{
    public static async Task<(MemberInvitationResult, SendInvitationEmailCommand?)> HandleAsync(
        InviteMemberCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        IOptions<InvitationOptions> invitationOptions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(invitationOptions);

        MemberInvitationOutcome? denied = await MemberInvitationRules.CheckLockedAccessAsync(platform, command.AccountId, command.OrganizationId, cancellationToken).ConfigureAwait(false);

        if (denied is not null)
        {
            return (MemberInvitationResult.Rejected(denied.Value), null);
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        RecipientCheck recipient = await MemberInvitationRules
            .CheckRecipientAsync(platform, command.OrganizationId, command.Email.Trim().ToUpperInvariant(), replacedInvitationId: null, now, cancellationToken)
            .ConfigureAwait(false);

        if (recipient.Rejection is not null)
        {
            return (MemberInvitationResult.Rejected(recipient.Rejection.Value), null);
        }

        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        recipient.Expired?.State = InvitationState.Expired;

        Invitation invitation = MemberInvitationFactory.CreatePending(command.OrganizationId, command.Email, command.Role, command.Language, now, invitationOptions.Value.MemberValidity);

        _ = platform.Invitations.Add(invitation);
        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.MemberInvited, command.OrganizationId, invitation.Id, command.AccountId, clientAddressHash, now));

        return (new MemberInvitationResult(MemberInvitationOutcome.Succeeded, invitation.Id), new SendInvitationEmailCommand(invitation.Id));
    }
}