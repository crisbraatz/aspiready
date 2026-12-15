using Aspiready.Core.Common.Paging;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Organizations.Members;

internal static class MemberPages
{
    public static async Task<MemberPage> LoadAsync(PlatformDbContext platform, Guid viewerAccountId, MembershipRole viewerRole, Guid organizationId, MembershipStatus status, int page, CancellationToken cancellationToken)
    {
        IQueryable<Membership> memberships = platform.Memberships
            .AsNoTracking()
            .Where(membership => membership.OrganizationId == organizationId && membership.Status == status);

        int total = await memberships.CountAsync(cancellationToken).ConfigureAwait(false);

        var rows = await memberships
            .Join(platform.Users, membership => membership.AccountId, account => account.Id, (membership, account) => new { account.Id, account.Name, account.Email, account.PhotoObjectId })
            .OrderBy(row => row.Name)
            .ThenBy(row => row.Id)
            .Skip((page - 1) * ListPaging.PageSize)
            .Take(ListPaging.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        MemberSummary[] items = [.. rows.Select(row => new MemberSummary(row.Id, row.Name, row.Email ?? string.Empty, row.Id == viewerAccountId, row.PhotoObjectId))];

        return new MemberPage(MemberQueryOutcome.Found, items, page, total, viewerRole);
    }
}