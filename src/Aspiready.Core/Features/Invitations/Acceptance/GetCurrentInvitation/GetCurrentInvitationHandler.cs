using Aspiready.Core.Common.Security;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Invitations.Acceptance.GetCurrentInvitation;

public static class GetCurrentInvitationHandler
{
    public static async Task<InvitationAccessResult> HandleAsync(
        GetCurrentInvitationQuery query,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        Invitation? invitation = await platform.Invitations
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == query.InvitationId, cancellationToken)
            .ConfigureAwait(false);

        bool administratorExists = await platform.PlatformAdministrators.AnyAsync(cancellationToken).ConfigureAwait(false);
        bool matches = TokenHasher.AreEqual(invitation?.TokenHash, query.TokenHash);

        return await InvitationAccess.ToResultAsync(platform, matches ? invitation : null, administratorExists, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }
}