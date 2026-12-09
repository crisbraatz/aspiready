using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Support;

internal static class PlatformAccountSeed
{
    public static async Task<Guid> AddAsync(
        IntegrationFixture fixture,
        ApiFactory api,
        string email,
        string name,
        AccountStatus status = AccountStatus.Active,
        DateTimeOffset? createdAt = null,
        DateTimeOffset? lastAccessAt = null,
        bool platformAdministrator = false)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(api);

        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(false);

        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, email, name).ConfigureAwait(false);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Users
                .Where(account => account.Id == accountId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(account => account.Status, status)
                        .SetProperty(account => account.CreatedAt, createdAt ?? fixture.Time.GetUtcNow())
                        .SetProperty(account => account.LastAccessAt, lastAccessAt),
                    TestContext.Current.CancellationToken)
                .ConfigureAwait(false);

            if (platformAdministrator)
            {
                _ = platform.PlatformAdministrators.Add(new PlatformAdministrator { AccountId = accountId, GrantedAt = fixture.Time.GetUtcNow() });
                _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
            }
        }

        return accountId;
    }

    public static async Task SetStatusAsync(IntegrationFixture fixture, Guid accountId, AccountStatus status)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Users
                .Where(account => account.Id == accountId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Status, status), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }
}