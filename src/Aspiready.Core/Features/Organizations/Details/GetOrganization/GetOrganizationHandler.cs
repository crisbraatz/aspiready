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
        return await platform.Organizations
            .AsNoTracking()
            .Where(organization => organization.Id == query.OrganizationId)
            .Select(organization => new GetOrganizationResult(
                GetOrganizationOutcome.Found,
                organization.Name,
                organization.Status,
                organization.LogoObjectId,
                platform.DatabaseLocations.Any(location => location.OrganizationId == organization.Id && location.LastMigratedAt != null),
                organization.Version))
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}