using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Grants;

public static class SensitiveOperationGrantConsumer
{
    public static async Task<bool> ConsumeAsync(PlatformDbContext platform, GrantRequirement requirement, Guid grantId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(requirement);

        int consumed = await Matching(platform, requirement, grantId, now)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(grant => grant.State, GrantState.Consumed)
                    .SetProperty(grant => grant.ConsumedAt, now),
                cancellationToken)
            .ConfigureAwait(false);

        return consumed == 1;
    }

    public static async Task<bool> IsUsableAsync(PlatformDbContext platform, GrantRequirement requirement, Guid grantId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(requirement);

        return await Matching(platform, requirement, grantId, now).AnyAsync(cancellationToken).ConfigureAwait(false);
    }

    private static IQueryable<SensitiveOperationGrant> Matching(PlatformDbContext platform, GrantRequirement requirement, Guid grantId, DateTimeOffset now)
    {
        return platform.SensitiveOperationGrants.Where(grant =>
            grant.Id == grantId
            && grant.AccountId == requirement.AccountId
            && grant.Action == requirement.Action
            && grant.ResourceId == requirement.ResourceId
            && grant.OrganizationId == requirement.OrganizationId
            && grant.State == GrantState.Granted
            && grant.ExpiresAt > now);
    }
}