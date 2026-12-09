using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Organizations.Members.Notifications.SendMembershipNotificationEmail;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Organizations.Members.UnblockMember;

public static class UnblockMemberHandler
{
    public static async Task<(MembershipChangeResult, SendMembershipNotificationEmailCommand?)> HandleAsync(
        UnblockMemberCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        MembershipChangeRequest request = new(MembershipChange.Unblock, command.AccountId, command.OrganizationId, command.MemberAccountId, command.ExpectedVersion, NewRole: null, command.ClientAddress);

        return await MembershipChangeRules.ApplyAsync(request, platform, addressHasher, timeProvider, cancellationToken).ConfigureAwait(false);
    }
}