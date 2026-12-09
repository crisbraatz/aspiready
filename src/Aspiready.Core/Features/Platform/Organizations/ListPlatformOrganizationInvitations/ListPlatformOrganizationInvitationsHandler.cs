using Aspiready.Core.Common.Paging;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Invitations.MemberInvitations;
using Aspiready.Core.Features.Invitations.MemberInvitations.ListPendingMemberInvitations;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizationInvitations;

public static class ListPlatformOrganizationInvitationsHandler
{
    public static async Task<ListPlatformOrganizationInvitationsResult> HandleAsync(ListPlatformOrganizationInvitationsQuery query, PlatformDbContext platform, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (!await PlatformAccess.IsActiveAdministratorAsync(platform, query.AccountId, cancellationToken).ConfigureAwait(false))
        {
            return ListPlatformOrganizationInvitationsResult.Forbidden;
        }

        if (!await platform.Organizations.AnyAsync(organization => organization.Id == query.OrganizationId, cancellationToken).ConfigureAwait(false))
        {
            return ListPlatformOrganizationInvitationsResult.NotFound;
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        IQueryable<Invitation> listed = MemberInvitationRules.Listed(platform.Invitations.AsNoTracking(), query.OrganizationId);
        int total = await listed.CountAsync(cancellationToken).ConfigureAwait(false);
        int page = ListPaging.ClampToLastPage(query.Page, total);

        List<Invitation> rows = await listed
            .OrderByDescending(invitation => invitation.CreatedAt)
            .ThenByDescending(invitation => invitation.Id)
            .Skip((page - 1) * ListPaging.PageSize)
            .Take(ListPaging.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        PendingMemberInvitation[] items = [.. rows.Select(invitation => new PendingMemberInvitation(invitation.Id, invitation.Email, invitation.OrganizationRole, invitation.SentAt, invitation.ExpiresAt, invitation.ExpiresAt <= now))];

        return new ListPlatformOrganizationInvitationsResult(PlatformOrganizationQueryOutcome.Found, items, page, total);
    }
}