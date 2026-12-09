using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Organizations;

public static class OrganizationAccess
{
    public static async Task<OrganizationAccessLevel> ResolveAsync(PlatformDbContext platform, Guid accountId, Guid organizationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        var facts = await platform.Users
            .Where(account => account.Id == accountId && account.Status == AccountStatus.Active)
            .Select(account => new
            {
                IsPlatformAdministrator = platform.PlatformAdministrators.Any(administrator => administrator.AccountId == account.Id),
                Role = platform.Memberships
                    .Where(membership => membership.AccountId == account.Id && membership.OrganizationId == organizationId && membership.Status == MembershipStatus.Active)
                    .Select(membership => (MembershipRole?)membership.Role)
                    .FirstOrDefault(),
            })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return facts is null ? OrganizationAccessLevel.None : Decide(facts.IsPlatformAdministrator, facts.Role);
    }

    public static async Task<bool> ResolveForLogoAsync(PlatformDbContext platform, Guid accountId, Guid organizationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        OrganizationAccessLevel level = await ResolveAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(false);

        if (level == OrganizationAccessLevel.None)
        {
            return false;
        }

        bool suspended = await IsSuspendedAsync(platform, organizationId, cancellationToken).ConfigureAwait(false);

        return !suspended || await PlatformAccess.IsActiveAdministratorAsync(platform, accountId, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<bool> IsSuspendedAsync(PlatformDbContext platform, Guid organizationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        return await platform.Organizations
            .AnyAsync(organization => organization.Id == organizationId && organization.Status == OrganizationStatus.Suspended, cancellationToken)
            .ConfigureAwait(false);
    }

    public static async Task<(OrganizationAdministration Administration, Organization? Organization)> LoadForAdministrationAsync(PlatformDbContext platform, Guid accountId, Guid organizationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        OrganizationAccessLevel level = await ResolveAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(false);

        if (level is OrganizationAccessLevel.Member or OrganizationAccessLevel.Administrator && await IsSuspendedAsync(platform, organizationId, cancellationToken).ConfigureAwait(false))
        {
            return (OrganizationAdministration.NotFound, null);
        }

        OrganizationAdministration administration = CheckAdministration(level);

        if (administration != OrganizationAdministration.Allowed)
        {
            return (administration, null);
        }

        Organization? organization = await platform.Organizations
            .SingleOrDefaultAsync(candidate => candidate.Id == organizationId, cancellationToken)
            .ConfigureAwait(false);

        return organization is null ? (OrganizationAdministration.NotFound, null) : (OrganizationAdministration.Allowed, organization);
    }

    public static async Task<OrganizationAccessLevel> ResolveForMembersAsync(PlatformDbContext platform, Guid accountId, Guid organizationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        OrganizationAccessLevel level = await ResolveAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(false);

        if (level is not (OrganizationAccessLevel.Member or OrganizationAccessLevel.Administrator))
        {
            return OrganizationAccessLevel.None;
        }

        bool active = await platform.Organizations
            .AnyAsync(organization => organization.Id == organizationId && organization.Status == OrganizationStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        return active ? level : OrganizationAccessLevel.None;
    }

    public static async Task<OrganizationAdministration> ResolveForMemberAdministrationAsync(PlatformDbContext platform, Guid accountId, Guid organizationId, CancellationToken cancellationToken)
    {
        OrganizationAccessLevel level = await ResolveForMembersAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(false);

        return CheckAdministration(level);
    }

    public static async Task<OrganizationAdministration> ResolveForLockedMemberAdministrationAsync(PlatformDbContext platform, Guid accountId, Guid organizationId, CancellationToken cancellationToken)
    {
        OrganizationAdministration administration = await ResolveForMemberAdministrationAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(false);

        if (administration != OrganizationAdministration.Allowed)
        {
            return administration;
        }

        await MembershipLock.AcquireAsync(platform, organizationId, cancellationToken).ConfigureAwait(false);

        return await ResolveForMemberAdministrationAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(false);
    }

    public static OrganizationAccessLevel Decide(bool isPlatformAdministrator, MembershipRole? role)
    {
        return role switch
        {
            MembershipRole.Administrator => OrganizationAccessLevel.Administrator,
            MembershipRole.Member => OrganizationAccessLevel.Member,
            _ => isPlatformAdministrator ? OrganizationAccessLevel.PlatformAdministrator : OrganizationAccessLevel.None,
        };
    }

    public static OrganizationAdministration CheckAdministration(OrganizationAccessLevel level)
    {
        return level switch
        {
            OrganizationAccessLevel.Administrator => OrganizationAdministration.Allowed,
            OrganizationAccessLevel.Member => OrganizationAdministration.Forbidden,
            OrganizationAccessLevel.None or OrganizationAccessLevel.PlatformAdministrator => OrganizationAdministration.NotFound,
            _ => OrganizationAdministration.NotFound,
        };
    }
}