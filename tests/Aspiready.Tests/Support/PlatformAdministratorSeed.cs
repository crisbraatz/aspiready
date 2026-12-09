using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

namespace Aspiready.Tests.Support;

internal static class PlatformAdministratorSeed
{
    public static async Task<SeededAccount> SignedInAsync(IntegrationFixture fixture, ApiFactory api, string email, bool platformAdministrator = true, string name = "Totp Person")
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(api);

        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(false);

        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, email, name).ConfigureAwait(false);

        if (platformAdministrator)
        {
            PlatformDbContext platform = PlatformData.Open(fixture);
            await using (platform.ConfigureAwait(false))
            {
                _ = platform.PlatformAdministrators.Add(new PlatformAdministrator { AccountId = accountId, GrantedAt = fixture.Time.GetUtcNow() });
                _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
            }
        }

        StartedDeviceSession started = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(false);
        SeededAccount seeded = new(api, accountId, started.Token);

        try
        {
            await seeded.Session.RefreshAntiforgeryAsync().ConfigureAwait(false);

            return seeded;
        }
        catch
        {
            seeded.Dispose();
            throw;
        }
    }
}