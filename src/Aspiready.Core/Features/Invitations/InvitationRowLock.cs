using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Invitations;

public static class InvitationRowLock
{
    public static async Task AcquireAsync(PlatformDbContext platform, Guid organizationId, Guid invitationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        string memberKind = nameof(InvitationKind.Member);

        _ = await platform.Database
            .ExecuteSqlAsync($"""SELECT 1 FROM "Invitations" WHERE "Id" = {invitationId} AND "OrganizationId" = {organizationId} AND "Kind" = {memberKind} FOR UPDATE""", cancellationToken)
            .ConfigureAwait(false);
    }
}