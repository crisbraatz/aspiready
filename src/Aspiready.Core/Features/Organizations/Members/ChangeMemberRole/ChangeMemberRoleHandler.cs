using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Organizations.Members.Notifications.SendMembershipNotificationEmail;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Organizations.Members.ChangeMemberRole;

public static class ChangeMemberRoleHandler
{
    public static async Task<(MembershipChangeResult, SendMembershipNotificationEmailCommand?)> HandleAsync(
        ChangeMemberRoleCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        MembershipChangeRequest request = new(MembershipChange.ChangeRole, command.AccountId, command.OrganizationId, command.MemberAccountId, command.ExpectedVersion, command.Role, command.ClientAddress);

        return await MembershipChangeRules.ApplyAsync(request, platform, addressHasher, timeProvider, cancellationToken).ConfigureAwait(false);
    }
}