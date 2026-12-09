using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Organizations.Details.GetOrganization;

public static class GetOrganizationHandler
{
    public static async Task<GetOrganizationResult> HandleAsync(GetOrganizationQuery query, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);

        OrganizationAccessLevel level = await OrganizationAccess.ResolveAsync(platform, query.AccountId, query.OrganizationId, cancellationToken).ConfigureAwait(false);

        if (level is OrganizationAccessLevel.Member or OrganizationAccessLevel.Administrator && await OrganizationAccess.IsSuspendedAsync(platform, query.OrganizationId, cancellationToken).ConfigureAwait(false))
        {
            return GetOrganizationResult.NotFound;
        }

        OrganizationAdministration administration = OrganizationAccess.CheckAdministration(level);

        GetOrganizationResult? denied = administration switch
        {
            OrganizationAdministration.Allowed => null,
            OrganizationAdministration.Forbidden => GetOrganizationResult.Forbidden,
            OrganizationAdministration.NotFound => GetOrganizationResult.NotFound,
            _ => GetOrganizationResult.NotFound,
        };

        return denied ?? await LoadAsync(query, platform, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<GetOrganizationResult> LoadAsync(GetOrganizationQuery query, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        GetOrganizationResult? found = await platform.Organizations
            .AsNoTracking()
            .Where(organization => organization.Id == query.OrganizationId && organization.Status != OrganizationStatus.Suspended)
            .Select(organization => new GetOrganizationResult(
                GetOrganizationOutcome.Found,
                organization.Name,
                organization.Status,
                organization.LogoObjectId,
                platform.DatabaseLocations.Any(location => location.OrganizationId == organization.Id && location.LastMigratedAt != null),
                organization.Version))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return found ?? GetOrganizationResult.NotFound;
    }
}