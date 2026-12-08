using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Invitations.Management.ChangeOrganizationInvitationRecipient;

public static class ChangeOrganizationInvitationRecipientHandler
{
    public static async Task<(InvitationManagementResult, SendInvitationEmailCommand?)> HandleAsync(
        ChangeOrganizationInvitationRecipientCommand command,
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

        OrganizationInvitationDecision decision = await OrganizationInvitationManagement
            .DecideAsync(platform, command.AccountId, command.OrganizationId, requiresPending: false, cancellationToken)
            .ConfigureAwait(false);

        if (decision.Outcome != InvitationManagementOutcome.Succeeded)
        {
            return (new InvitationManagementResult(decision.Outcome), null);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        Invitation replacement = OrganizationInvitationManagement.Replace(platform, decision.Latest!, command.Email, command.Language, now, invitationOptions.Value.OrganizationValidity);

        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.InvitationRecipientChanged, command.OrganizationId, replacement.Id, command.AccountId, clientAddressHash, now));

        SendInvitationEmailCommand? send = decision.DatabaseReady ? new SendInvitationEmailCommand(replacement.Id) : null;

        return (new InvitationManagementResult(InvitationManagementOutcome.Succeeded), send);
    }
}