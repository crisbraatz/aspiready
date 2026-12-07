using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Recovery.GetRecoveryPasskeySubject;

public static class GetRecoveryPasskeySubjectHandler
{
    public static async Task<GetRecoveryPasskeySubjectResult> HandleAsync(
        GetRecoveryPasskeySubjectQuery query,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        Guid? accountId = await RecoveryAccess
            .Live(platform, query.RecoveryId, query.StateVersion, timeProvider.GetUtcNow(), RecoveryStage.SessionOpen)
            .Select(recovery => recovery.AccountId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (accountId is null)
        {
            return GetRecoveryPasskeySubjectResult.NotFound;
        }

        Account? account = await platform.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == accountId && candidate.Status == AccountStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        return account is null
            ? GetRecoveryPasskeySubjectResult.NotFound
            : new GetRecoveryPasskeySubjectResult(GetRecoveryPasskeySubjectOutcome.Found, account.Id, account.Email ?? string.Empty, account.Name);
    }
}