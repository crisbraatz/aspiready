using Aspiready.Core.Common.Security;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Invitations.Acceptance.ExchangeInvitationToken;

public static class ExchangeInvitationTokenHandler
{
    public const int MaxTokenLength = 128;

    private const string MalformedTokenPlaceholder = "malformed";

    public static async Task<InvitationAccessResult> HandleAsync(
        ExchangeInvitationTokenCommand command,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        bool wellFormed = !string.IsNullOrWhiteSpace(command.Token) && command.Token.Length <= MaxTokenLength;
        string token = wellFormed ? command.Token! : MalformedTokenPlaceholder;
        string tokenHash = TokenHasher.Hash(token);

        Invitation? invitation = await platform.Invitations
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.TokenHash == tokenHash, cancellationToken)
            .ConfigureAwait(false);

        bool administratorExists = await platform.PlatformAdministrators.AnyAsync(cancellationToken).ConfigureAwait(false);
        bool matches = wellFormed && TokenHasher.AreEqual(tokenHash, invitation?.TokenHash);

        return await InvitationAccess.ToResultAsync(platform, matches ? invitation : null, administratorExists, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }
}