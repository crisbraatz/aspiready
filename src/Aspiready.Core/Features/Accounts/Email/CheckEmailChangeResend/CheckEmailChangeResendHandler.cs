using Aspiready.Core.Common.Time;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Email.CheckEmailChangeResend;

public static class CheckEmailChangeResendHandler
{
    public static async Task<CheckEmailChangeResendResult> HandleAsync(
        CheckEmailChangeResendQuery query,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        AccountEmailChange? change = await EmailChangeAccess
            .Pending(platform, query.AccountId, now)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return change switch
        {
            null => CheckEmailChangeResendResult.NotPending,
            _ when AccountEmailChange.CanResend(change.CodeRequestedAt, now) => CheckEmailChangeResendResult.Allowed(change.NormalizedNewEmail),
            _ => CheckEmailChangeResendResult.TooSoon(AccountEmailChange.SecondsUntilResend(change.CodeRequestedAt, now)),
        };
    }
}