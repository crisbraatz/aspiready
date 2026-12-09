using System.Net;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Aspiready.Tests.Features.Platform.Accounts;

[Trait("Category", "Integration")]
public sealed class PlatformAuthorizationRaceTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await PlatformAccountChangeContract.InitializeAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("revoked")]
    [InlineData("blocked")]
    public async Task AnAdministratorLosingAccessWhileTheirRequestWaitsForTheLockIsRefused(string loss)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount actor = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "actor-admin@example.test", name: "Aria Actor").ConfigureAwait(true);
        using SeededAccount keeper = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "keeper-admin@example.test", name: "Kai Keeper").ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "tiago@example.test", "Tiago Target").ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            IDbContextTransaction transaction = await platform.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(true);
            await using (transaction.ConfigureAwait(true))
            {
                await PlatformAdministratorLock.AcquireAsync(platform, cancellationToken).ConfigureAwait(true);
                await LoseAccessAsync(platform, actor.AccountId, loss, cancellationToken).ConfigureAwait(true);

                Task<HttpResponseMessage> request = PlatformAccountChangeSupport.BlockAsync(actor.Session, target, PlatformAccountChangeSupport.IfMatch(before));

                await LockWaiters.WaitForOneAsync(fixture, cancellationToken).ConfigureAwait(true);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(true);

                using HttpResponseMessage response = await request.ConfigureAwait(true);

                using System.Text.Json.JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
            }
        }

        await PlatformAccountChangeContract.AssertUnchangedAsync(fixture, target, before, targetIsAdministrator: false).ConfigureAwait(true);
    }

    private static async Task LoseAccessAsync(PlatformDbContext platform, Guid accountId, string loss, CancellationToken cancellationToken)
    {
        _ = string.Equals(loss, "revoked", StringComparison.Ordinal)
            ? await platform.PlatformAdministrators.Where(administrator => administrator.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false)
            : await platform.Users
                .Where(account => account.Id == accountId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Status, AccountStatus.Blocked), cancellationToken)
                .ConfigureAwait(false);
    }
}