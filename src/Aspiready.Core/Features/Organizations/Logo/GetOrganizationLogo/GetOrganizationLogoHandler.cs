using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Storage;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Organizations.Logo.GetOrganizationLogo;

public static class GetOrganizationLogoHandler
{
    public static async Task<GetOrganizationLogoResult> HandleAsync(GetOrganizationLogoQuery query, PlatformDbContext platform, ObjectStorage storage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(storage);

        OrganizationAccessLevel level = await OrganizationAccess.ResolveAsync(platform, query.AccountId, query.OrganizationId, cancellationToken).ConfigureAwait(false);

        if (level == OrganizationAccessLevel.None)
        {
            return GetOrganizationLogoResult.NotFound;
        }

        var logo = await platform.Organizations
            .AsNoTracking()
            .Where(organization => organization.Id == query.OrganizationId)
            .Select(organization => new { organization.LogoObjectId, organization.LogoContentType })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (logo?.LogoObjectId is not { } objectId || logo.LogoContentType is null || query.LogoVersion != objectId)
        {
            return GetOrganizationLogoResult.NotFound;
        }

        try
        {
            StoredObject? image = await storage.OpenReadAsync(OrganizationLogo.ObjectKey(query.OrganizationId, objectId), cancellationToken).ConfigureAwait(false);

            return image is null ? GetOrganizationLogoResult.NotFound : new GetOrganizationLogoResult(GetOrganizationLogoOutcome.Found, image, logo.LogoContentType);
        }
        catch (ObjectStorageUnavailableException)
        {
            return GetOrganizationLogoResult.StorageUnavailable;
        }
    }
}