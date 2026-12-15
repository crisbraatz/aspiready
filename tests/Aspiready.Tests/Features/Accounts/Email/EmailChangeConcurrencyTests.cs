using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Email;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Aspiready.Tests.Features.Accounts.Email;

[Trait("Category", "Integration")]
public sealed class EmailChangeConcurrencyTests : IAsyncLifetime
{
    private const string Code = "042917";

    private const string Contested = "contested@example.test";

    public async ValueTask InitializeAsync()
    {
        await EmailChangeFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TwoConfirmationsForTheSameAddressHaveOneWinnerAndTheLoserGets409()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount first = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "first-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount second = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "second-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, first.AccountId, Contested, code: Code).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, second.AccountId, Contested, code: Code).ConfigureAwait(true);

        Task<HttpResponseMessage> firstRequest = first.Session.PostAsync(EmailChangeFlow.ConfirmationPath, new { code = Code });
        Task<HttpResponseMessage> secondRequest = second.Session.PostAsync(EmailChangeFlow.ConfirmationPath, new { code = Code });
        HttpResponseMessage[] responses = await Task.WhenAll(firstRequest, secondRequest).ConfigureAwait(true);

        try
        {
            Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
            HttpResponseMessage loser = responses.Single(response => response.StatusCode == HttpStatusCode.Conflict);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(loser, HttpStatusCode.Conflict, "emailChange.unavailable").ConfigureAwait(true);
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }

        Account[] holders = await HoldersAsync(fixture, Contested).ConfigureAwait(true);

        _ = Assert.Single(holders);
        await EmailChangeFlow.AssertQueuedAsync(fixture, 1).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAccountCreatedForTheAddressWhileTheConfirmationWaitsWinsAndTheConfirmationGets409()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "waiting-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, Contested, code: Code).ConfigureAwait(true);
        Guid newcomer = Guid.CreateVersion7();

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            IDbContextTransaction transaction = await platform.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(true);
            await using (transaction.ConfigureAwait(true))
            {
                _ = platform.Users.Add(new Account
                {
                    Id = newcomer,
                    UserName = Contested,
                    NormalizedUserName = Contested.ToUpperInvariant(),
                    Email = Contested,
                    NormalizedEmail = Contested.ToUpperInvariant(),
                    EmailConfirmed = true,
                    Name = "Newcomer",
                    Language = "en",
                    Status = AccountStatus.Active,
                    CreatedAt = fixture.Time.GetStorableUtcNow(),
                });
                _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

                Task<HttpResponseMessage> request = account.Session.PostAsync(EmailChangeFlow.ConfirmationPath, new { code = Code });

                await LockWaiters.WaitForOneAsync(fixture, cancellationToken).ConfigureAwait(true);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(true);

                using HttpResponseMessage response = await request.ConfigureAwait(true);

                using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "emailChange.unavailable").ConfigureAwait(true);
            }
        }

        Assert.Equal("waiting-before@example.test", (await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true)).Email);
        Assert.Equal(newcomer, Assert.Single(await HoldersAsync(fixture, Contested).ConfigureAwait(true)).Id);
        Assert.Equal(EmailChangeState.CodePending, Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true)).State);
        await EmailChangeFlow.AssertQueuedAsync(fixture, 0).ConfigureAwait(true);
    }

    [Fact]
    public async Task ConcurrentWrongCodesNeverExceedTheAttemptBudget()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "burst-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, Contested, code: Code).ConfigureAwait(true);

        HttpResponseMessage[] responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(index => account.Session.PostAsync(EmailChangeFlow.ConfirmationPath, new { code = (111110 + index).ToString(System.Globalization.CultureInfo.InvariantCulture) }))).ConfigureAwait(true);

        try
        {
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode));
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }

        Assert.Empty(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));

        using HttpResponseMessage correct = await account.Session.PostAsync(EmailChangeFlow.ConfirmationPath, new { code = Code }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(correct, HttpStatusCode.BadRequest, "emailChange.codeInvalid").ConfigureAwait(true);
        Assert.Equal("burst-before@example.test", (await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true)).Email);
    }

    private static async Task<Account[]> HoldersAsync(IntegrationFixture fixture, string address)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            string normalized = address.ToUpperInvariant();

            return await platform.Users.AsNoTracking().Where(account => account.NormalizedUserName == normalized || account.NormalizedEmail == normalized).ToArrayAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}