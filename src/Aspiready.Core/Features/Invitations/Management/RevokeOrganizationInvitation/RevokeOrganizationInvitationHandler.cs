using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Invitations.Management.RevokeOrganizationInvitation;

public static class RevokeOrganizationInvitationHandler
{
    public static async Task<InvitationManagementResult> HandleAsync(
        RevokeOrganizationInvitationCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        OrganizationInvitationDecision decision = await OrganizationInvitationManagement
            .DecideAsync(platform, command.AccountId, command.OrganizationId, requiresPending: true, cancellationToken)
            .ConfigureAwait(false);

        if (decision.Outcome != InvitationManagementOutcome.Succeeded)
        {
            return new InvitationManagementResult(decision.Outcome);
        }

        Invitation latest = decision.Latest!;
        DateTimeOffset now = timeProvider.GetUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        OrganizationInvitationManagement.Revoke(latest);

        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.InvitationRevoked, command.OrganizationId, latest.Id, command.AccountId, clientAddressHash, now));

        return new InvitationManagementResult(InvitationManagementOutcome.Succeeded);
    }
}