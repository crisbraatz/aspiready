using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Security.GetAccountSecurity;

public static class GetAccountSecurityHandler
{
    public static async Task<GetAccountSecurityResult> HandleAsync(GetAccountSecurityQuery query, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);

        GetAccountSecurityResult? result = await platform.Users
            .AsNoTracking()
            .Where(account => account.Id == query.AccountId)
            .Select(account => new GetAccountSecurityResult(GetAccountSecurityOutcome.Found, account.Name, account.Email, account.TwoFactorEnabled, account.RecoveryKeyCreatedAt, account.RecoveryKeyAcknowledgedAt != null, platform.PlatformAdministrators.Any(administrator => administrator.AccountId == account.Id)))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return result ?? GetAccountSecurityResult.NotFound;
    }
}