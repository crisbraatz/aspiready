using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizations;

public static class ListPlatformOrganizationsHandler
{
    public const int DefaultPageSize = 50;

    public const int MaxPageSize = 100;

    public static async Task<ListPlatformOrganizationsResult> HandleAsync(
        ListPlatformOrganizationsQuery query,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        IOptions<OrganizationOptions> organizationOptions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(organizationOptions);

        if (!await platform.PlatformAdministrators.AnyAsync(administrator => administrator.AccountId == query.AccountId, cancellationToken).ConfigureAwait(false))
        {
            return ListPlatformOrganizationsResult.Forbidden;
        }

        int page = Math.Max(query.Page, 1);
        int pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
        int total = await platform.Organizations.CountAsync(cancellationToken).ConfigureAwait(false);

        List<OrganizationRow> rows = await platform.Organizations
            .AsNoTracking()
            .OrderByDescending(organization => organization.CreatedAt)
            .ThenBy(organization => organization.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(organization => new OrganizationRow(
                organization.Id,
                organization.Name,
                organization.Status,
                organization.LogoObjectId,
                organization.CreatedAt,
                platform.DatabaseLocations
                    .Where(location => location.OrganizationId == organization.Id)
                    .Select(location => location.DatabaseName)
                    .FirstOrDefault(),
                platform.DatabaseLocations.Any(location => location.OrganizationId == organization.Id && location.LastMigratedAt != null)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, Invitation> latest = await LoadLatestInvitationsAsync(platform, [.. rows.Select(row => row.Id)], cancellationToken).ConfigureAwait(false);
        DateTimeOffset now = timeProvider.GetUtcNow();

        PlatformOrganizationSummary[] items = [.. rows.Select(row => ToSummary(row, latest.GetValueOrDefault(row.Id), now))];

        return new ListPlatformOrganizationsResult(ListPlatformOrganizationsOutcome.Listed, items, page, pageSize, total, organizationOptions.Value.AllowMultiple);
    }

    private static async Task<Dictionary<Guid, Invitation>> LoadLatestInvitationsAsync(PlatformDbContext platform, Guid[] organizationIds, CancellationToken cancellationToken)
    {
        List<Invitation> invitations = await platform.Invitations
            .AsNoTracking()
            .Where(invitation => organizationIds.Contains(invitation.OrganizationId))
            .OrderByDescending(invitation => invitation.State == InvitationState.Pending)
            .ThenByDescending(invitation => invitation.CreatedAt)
            .ThenByDescending(invitation => invitation.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return invitations
            .GroupBy(invitation => invitation.OrganizationId)
            .ToDictionary(group => group.Key, group => group.First());
    }

    private static PlatformOrganizationSummary ToSummary(OrganizationRow row, Invitation? invitation, DateTimeOffset now)
    {
        return new PlatformOrganizationSummary(
            row.Id,
            row.Name,
            ToStatus(row.Status, row.Ready),
            invitation is { State: InvitationState.Pending } pending && pending.ExpiresAt > now ? pending.Email : null,
            IsManageable(row.Status, invitation),
            row.DatabaseName ?? OrganizationDatabaseName.For(row.Id),
            row.LogoObjectId,
            row.CreatedAt);
    }

    private static PlatformOrganizationStatus ToStatus(OrganizationStatus status, bool databaseReady)
    {
        return (databaseReady, status) switch
        {
            (_, OrganizationStatus.Suspended) => PlatformOrganizationStatus.Suspended,
            (false, OrganizationStatus.NeedsConfiguration or OrganizationStatus.Active) => PlatformOrganizationStatus.Preparing,
            (true, OrganizationStatus.NeedsConfiguration) => PlatformOrganizationStatus.NeedsConfiguration,
            (true, OrganizationStatus.Active) => PlatformOrganizationStatus.Active,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown organization status."),
        };
    }

    private static bool IsManageable(OrganizationStatus status, Invitation? invitation)
    {
        return status == OrganizationStatus.NeedsConfiguration
            && invitation is { Kind: InvitationKind.Organization, State: not InvitationState.Accepted };
    }

    private sealed record OrganizationRow(Guid Id, string? Name, OrganizationStatus Status, Guid? LogoObjectId, DateTimeOffset CreatedAt, string? DatabaseName, bool Ready);
}