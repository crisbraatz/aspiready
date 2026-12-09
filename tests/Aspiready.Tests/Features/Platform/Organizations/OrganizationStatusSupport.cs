using System.Globalization;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Platform.Organizations;

internal static class OrganizationStatusSupport
{
    public static string Path(Guid organizationId)
    {
        return $"/api/platform/organizations/{organizationId}/suspension";
    }

    public static async Task<Organization> ReadAsync(IntegrationFixture fixture, Guid organizationId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Organizations.AsNoTracking().SingleAsync(organization => organization.Id == organizationId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static string IfMatch(Organization organization)
    {
        ArgumentNullException.ThrowIfNull(organization);

        return organization.Version.ToString(CultureInfo.InvariantCulture);
    }

    public static async Task<HttpResponseMessage> SuspendAsync(ApiSession session, Guid organizationId, string? ifMatch, bool withAntiforgery = true)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.RequestAsync(HttpMethod.Post, Path(organizationId), body: null, withAntiforgery, ifMatch).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> ReactivateAsync(ApiSession session, Guid organizationId, string? ifMatch, bool withAntiforgery = true)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.RequestAsync(HttpMethod.Delete, Path(organizationId), body: null, withAntiforgery, ifMatch).ConfigureAwait(false);
    }

    public static async Task<AuditEntry[]> AuditAsync(IntegrationFixture fixture, string action)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.AuditEntries.AsNoTracking().Where(entry => entry.Action == action).ToArrayAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task SetOrganizationStatusAsync(IntegrationFixture fixture, Guid organizationId, OrganizationStatus status)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Organizations
                .Where(organization => organization.Id == organizationId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(organization => organization.Status, status), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }
}