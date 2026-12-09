using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Platform.Organizations.GetPlatformOrganization;

public static class GetPlatformOrganizationHandler
{
    public static async Task<GetPlatformOrganizationResult> HandleAsync(GetPlatformOrganizationQuery query, PlatformDbContext platform, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (!await PlatformAccess.IsActiveAdministratorAsync(platform, query.AccountId, cancellationToken).ConfigureAwait(false))
        {
            return GetPlatformOrganizationResult.Forbidden;
        }

        OrganizationRow? row = await platform.Organizations
            .AsNoTracking()
            .Where(organization => organization.Id == query.OrganizationId)
            .Select(organization => new OrganizationRow(
                organization.Id,
                organization.Name,
                organization.Status,
                organization.LogoObjectId,
                organization.CreatedAt,
                organization.Version,
                platform.DatabaseLocations
                    .Where(location => location.OrganizationId == organization.Id)
                    .Select(location => location.DatabaseName)
                    .FirstOrDefault(),
                platform.DatabaseLocations.Any(location => location.OrganizationId == organization.Id && location.LastMigratedAt != null)))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
        {
            return GetPlatformOrganizationResult.NotFound;
        }

        Dictionary<Guid, Invitation> latest = await ResponsibleInvitations.LoadLatestAsync(platform, [row.Id], cancellationToken).ConfigureAwait(false);
        Invitation? invitation = latest.GetValueOrDefault(row.Id);
        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        PlatformOrganizationDetail detail = new(
            row.Id,
            row.Name,
            PlatformOrganizationStatuses.From(row.Status, row.Ready),
            ResponsibleInvitations.PendingEmail(invitation, now),
            ResponsibleInvitations.IsManageable(row.Status, invitation),
            row.DatabaseName ?? OrganizationDatabaseName.For(row.Id),
            row.LogoObjectId,
            row.CreatedAt,
            row.Version);

        return new GetPlatformOrganizationResult(PlatformOrganizationQueryOutcome.Found, detail);
    }

    private sealed record OrganizationRow(Guid Id, string? Name, OrganizationStatus Status, Guid? LogoObjectId, DateTimeOffset CreatedAt, uint Version, string? DatabaseName, bool Ready);
}