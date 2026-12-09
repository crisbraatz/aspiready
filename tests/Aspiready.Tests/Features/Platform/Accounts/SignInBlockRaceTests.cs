using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Platform.Accounts;

[Trait("Category", "Integration")]
public sealed class SignInBlockRaceTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await PlatformAccountChangeContract.InitializeAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ABlockCommittedBetweenTheSignInReadAndItsWriteDoesNotThrowAndTheSessionIsInert()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "tiago@example.test", "Tiago Target").ConfigureAwait(true);
        StartedDeviceSession started;

        PlatformDbContext signIn = PlatformData.Open(fixture);
        await using (signIn.ConfigureAwait(true))
        {
            Account read = await signIn.Users.SingleAsync(account => account.Id == target, cancellationToken).ConfigureAwait(true);
            await PlatformAccountSeed.SetStatusAsync(fixture, target, AccountStatus.Blocked).ConfigureAwait(true);
            PlatformDbContext other = PlatformData.Open(fixture);
            await using (other.ConfigureAwait(true))
            {
                _ = await other.Users.Where(account => account.Id == target).ExecuteUpdateAsync(setters => setters.SetProperty(account => account.AdministrationVersion, account => account.AdministrationVersion + 1), cancellationToken).ConfigureAwait(true);
            }

            started = DeviceSessionStarter.Start(signIn, read, SessionSeed.ChromeOnMac, "seeded-client-address", fixture.Time.GetUtcNow());
            _ = await signIn.SaveChangesAsync(cancellationToken).ConfigureAwait(true);
        }

        using ApiSession session = await SessionSeed.SignedInAsync(api, started).ConfigureAwait(true);
        using HttpResponseMessage response = await session.GetAsync("/api/account/sessions").ConfigureAwait(true);

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(AccountStatus.Blocked, (await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true)).Status);
    }
}