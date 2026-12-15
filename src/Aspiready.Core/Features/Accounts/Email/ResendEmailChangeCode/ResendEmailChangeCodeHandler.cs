using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Email.SendEmailChangeCode;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Email.ResendEmailChangeCode;

public static class ResendEmailChangeCodeHandler
{
    public static async Task<(ResendEmailChangeCodeResult, SendEmailChangeCodeCommand?)> HandleAsync(
        ResendEmailChangeCodeCommand command,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        DateTimeOffset resendableSince = now - AccountEmailChange.ResendInterval;
        DateTimeOffset expiresAt = now + AccountEmailChange.Lifetime;

        await AccountRowLock.AcquireAsync(platform, command.AccountId, cancellationToken).ConfigureAwait(false);

        AccountEmailChange? change = await EmailChangeAccess
            .Pending(platform, command.AccountId, now)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (change is null)
        {
            return (ResendEmailChangeCodeResult.NotPending, null);
        }

        if (change.CodeRequestedAt > resendableSince)
        {
            return (ResendEmailChangeCodeResult.TooSoon(AccountEmailChange.SecondsUntilResend(change.CodeRequestedAt, now)), null);
        }

        change.CodeRequestedAt = now;
        change.CodeHash = null;
        change.CodeIssuedAt = null;
        change.ExpiresAt = expiresAt;

        SendEmailChangeCodeCommand? delivery = command.CodeDeliveryAllowed ? new SendEmailChangeCodeCommand(change.Id, now) : null;

        return (ResendEmailChangeCodeResult.Resent(now + AccountEmailChange.ResendInterval, expiresAt), delivery);
    }
}