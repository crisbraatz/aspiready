using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Organizations.Members;

internal static class MembershipChangeSupport
{
    public static async Task<Membership> ReadAsync(IntegrationFixture fixture, Guid organizationId, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Memberships
                .AsNoTracking()
                .SingleAsync(membership => membership.OrganizationId == organizationId && membership.AccountId == accountId, TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }

    public static async Task<AuditEntry[]> AuditAsync(IntegrationFixture fixture, string action)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.AuditEntries
                .AsNoTracking()
                .Where(entry => entry.Action == action)
                .ToArrayAsync(TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }

    public static string IfMatch(Membership membership)
    {
        ArgumentNullException.ThrowIfNull(membership);

        return membership.Version.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}