using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Accounts.Email;

public static class EmailChangeAccess
{
    public static IQueryable<AccountEmailChange> Pending(PlatformDbContext platform, Guid accountId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(platform);

        return platform.AccountEmailChanges.Where(change =>
            change.AccountId == accountId
            && change.State == EmailChangeState.CodePending
            && change.ExpiresAt > now
            && change.FailedAttempts < AccountEmailChange.MaxFailedAttempts);
    }
}