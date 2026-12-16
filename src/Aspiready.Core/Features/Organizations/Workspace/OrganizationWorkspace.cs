using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;

using Wolverine;

namespace Aspiready.Core.Features.Organizations.Workspace;

public sealed class OrganizationWorkspace(PlatformDbContext platform, IMessageBus bus)
{
    public async Task<OrganizationWorkspaceResult<TResult>> InvokeAsync<TResult>(Guid accountId, Guid organizationId, Func<OrganizationMember, object> message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        OrganizationAccessLevel level = await OrganizationAccess.ResolveForMembersAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(false);

        if (level == OrganizationAccessLevel.None)
        {
            return new OrganizationWorkspaceResult<TResult>(OrganizationWorkspaceOutcome.NotFound, default);
        }

        if (!await IsDatabaseCurrentAsync(organizationId, cancellationToken).ConfigureAwait(false))
        {
            return new OrganizationWorkspaceResult<TResult>(OrganizationWorkspaceOutcome.Unavailable, default);
        }

        MembershipRole role = level == OrganizationAccessLevel.Administrator ? MembershipRole.Administrator : MembershipRole.Member;
        OrganizationMember member = new(accountId, organizationId, role);
        TResult value = await bus.InvokeForTenantAsync<TResult>(OrganizationTenantSource.TenantIdFor(organizationId), message(member), cancellationToken).ConfigureAwait(false);

        return new OrganizationWorkspaceResult<TResult>(OrganizationWorkspaceOutcome.Succeeded, value);
    }

    private async Task<bool> IsDatabaseCurrentAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        string currentVersion = OrganizationSchema.CurrentVersion;

        return await platform.DatabaseLocations
            .AsNoTracking()
            .AnyAsync(
                location => location.OrganizationId == organizationId
                    && location.LastMigratedAt != null
                    && location.LastFailure == null
                    && location.SchemaVersion == currentVersion,
                cancellationToken)
            .ConfigureAwait(false);
    }
}