using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Organizations.Members;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Invitations.MemberInvitations.ListPendingMemberInvitations;

public static class ListPendingMemberInvitationsHandler
{
    public static async Task<ListPendingMemberInvitationsResult> HandleAsync(ListPendingMemberInvitationsQuery query, PlatformDbContext platform, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        int page = MemberPaging.NormalizePage(query.Page);
        MemberInvitationOutcome? denied = await MemberInvitationRules.CheckAccessAsync(platform, query.AccountId, query.OrganizationId, cancellationToken).ConfigureAwait(false);

        if (denied is not null)
        {
            return ListPendingMemberInvitationsResult.Rejected(denied.Value, page);
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        IQueryable<Invitation> listed = MemberInvitationRules.Listed(platform.Invitations.AsNoTracking(), query.OrganizationId);
        int total = await listed.CountAsync(cancellationToken).ConfigureAwait(false);

        List<Invitation> rows = await listed
            .OrderByDescending(invitation => invitation.CreatedAt)
            .ThenByDescending(invitation => invitation.Id)
            .Skip((page - 1) * MemberPaging.PageSize)
            .Take(MemberPaging.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        PendingMemberInvitation[] items = [.. rows.Select(invitation => new PendingMemberInvitation(invitation.Id, invitation.Email, invitation.OrganizationRole, invitation.SentAt, invitation.ExpiresAt, invitation.ExpiresAt <= now))];

        return new ListPendingMemberInvitationsResult(MemberInvitationOutcome.Succeeded, items, page, total);
    }
}