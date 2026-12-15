using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Organizations.Members.GetMember;

public static class GetMemberHandler
{
    public static async Task<MemberDetailResult> HandleAsync(GetMemberQuery query, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);

        OrganizationAccessLevel level = await OrganizationAccess.ResolveForMembersAsync(platform, query.AccountId, query.OrganizationId, cancellationToken).ConfigureAwait(false);

        if (level == OrganizationAccessLevel.None)
        {
            return MemberDetailResult.OrganizationNotFound;
        }

        MembershipRole viewerRole = ViewerRoles.From(level);
        MembershipStatus[] visibleStatuses = viewerRole == MembershipRole.Administrator ? [MembershipStatus.Active, MembershipStatus.Blocked] : [MembershipStatus.Active];

        MemberDetail? member = await platform.Memberships
            .AsNoTracking()
            .Where(membership => membership.OrganizationId == query.OrganizationId && membership.AccountId == query.MemberAccountId && visibleStatuses.Contains(membership.Status))
            .Join(platform.Users, membership => membership.AccountId, account => account.Id, (membership, account) => new MemberDetail(
                account.Id,
                account.Name,
                account.Email ?? string.Empty,
                membership.Role,
                membership.Status,
                membership.JoinedAt,
                account.Id == query.AccountId,
                membership.Version,
                account.PhotoObjectId))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return member is null
            ? MemberDetailResult.MembershipNotFound
            : new MemberDetailResult(MemberQueryOutcome.Found, member, viewerRole);
    }
}