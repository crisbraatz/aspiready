using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Invitations.MemberInvitations.ChangeMemberInvitationRecipient;

public static class ChangeMemberInvitationRecipientHandler
{
    public static async Task<(MemberInvitationResult, SendInvitationEmailCommand?)> HandleAsync(
        ChangeMemberInvitationRecipientCommand command,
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

        Invitation? invitation = await MemberInvitationRules.FindLockedAsync(platform, command.OrganizationId, command.InvitationId, cancellationToken).ConfigureAwait(false);

        if (invitation is null)
        {
            return (MemberInvitationResult.Rejected(MemberInvitationOutcome.InvitationNotFound), null);
        }

        if (invitation.State != InvitationState.Pending)
        {
            return (MemberInvitationResult.Rejected(MemberInvitationOutcome.NotPending), null);
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        RecipientCheck recipient = await MemberInvitationRules
            .CheckRecipientAsync(platform, command.OrganizationId, command.Email.Trim().ToUpperInvariant(), invitation.Id, now, cancellationToken)
            .ConfigureAwait(false);

        if (recipient.Rejection is not null)
        {
            return (MemberInvitationResult.Rejected(recipient.Rejection.Value), null);
        }

        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        recipient.Expired?.State = InvitationState.Expired;

        Invitation replacement = MemberInvitationRules.Replace(platform, invitation, command.Email, now, invitationOptions.Value.MemberValidity);

        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.InvitationRecipientChanged, command.OrganizationId, replacement.Id, command.AccountId, clientAddressHash, now));

        return (new MemberInvitationResult(MemberInvitationOutcome.Succeeded, replacement.Id), new SendInvitationEmailCommand(replacement.Id));
    }
}