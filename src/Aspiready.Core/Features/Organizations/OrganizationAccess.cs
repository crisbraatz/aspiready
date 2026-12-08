using Aspiready.Core.Features.Accounts;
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

    public static async Task<(OrganizationAdministration Administration, Organization? Organization)> LoadForAdministrationAsync(PlatformDbContext platform, Guid accountId, Guid organizationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        OrganizationAccessLevel level = await ResolveAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(false);
        OrganizationAdministration administration = CheckAdministration(level);

        if (administration != OrganizationAdministration.Allowed)
        {
            return (administration, null);
        }

        Organization? organization = await platform.Organizations
            .SingleOrDefaultAsync(candidate => candidate.Id == organizationId && candidate.Status != OrganizationStatus.Suspended, cancellationToken)
            .ConfigureAwait(false);

        return organization is null ? (OrganizationAdministration.NotFound, null) : (OrganizationAdministration.Allowed, organization);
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