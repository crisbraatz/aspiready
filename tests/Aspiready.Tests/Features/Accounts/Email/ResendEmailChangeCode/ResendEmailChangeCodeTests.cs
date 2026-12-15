using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Email;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Email.ResendEmailChangeCode;

[Trait("Category", "Integration")]
public sealed class ResendEmailChangeCodeTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await EmailChangeFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task AResendBeforeSixtySecondsAnswers429WithTheSecondsToWaitAndChangesNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-early@example.test", platformAdministrator: false).ConfigureAwait(true);
        AccountEmailChange seeded = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, "resend-new@example.test", code: "042917", codeAge: TimeSpan.FromSeconds(20)).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.PostAsync(EmailChangeFlow.ResendPath, body: null).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
        Assert.Equal("40", Assert.Single(response.Headers.GetValues("Retry-After")));
        AccountEmailChange stored = Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
        Assert.Equal(seeded.CodeHash, stored.CodeHash);
        Assert.Equal(seeded.CodeRequestedAt, stored.CodeRequestedAt);
        await EmailChangeFlow.AssertQueuedAsync(fixture, 0).ConfigureAwait(true);
    }

    [Fact]
    public async Task AResendAfterSixtySecondsReplacesTheCodeKeepsTheAttemptsAndQueuesOneMessage()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-late@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, "resend-new@example.test", code: "042917", codeAge: TimeSpan.FromSeconds(60)).ConfigureAwait(true);
        await SetFailedAttemptsAsync(fixture, 3).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.PostAsync(EmailChangeFlow.ResendPath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
        DateTimeOffset now = fixture.Time.GetStorableUtcNow();
        AccountEmailChange stored = Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));

        Assert.Equal(now + AccountEmailChange.ResendInterval, body.RootElement.GetProperty("resendAvailableAt").GetDateTimeOffset());
        Assert.Equal(now + AccountEmailChange.Lifetime, body.RootElement.GetProperty("expiresAt").GetDateTimeOffset());
        Assert.Null(stored.CodeHash);
        Assert.Null(stored.CodeIssuedAt);
        Assert.Equal(now, stored.CodeRequestedAt);
        Assert.Equal(now + AccountEmailChange.Lifetime, stored.ExpiresAt);
        Assert.Equal(3, stored.FailedAttempts);
        await EmailChangeFlow.AssertQueuedAsync(fixture, 1).ConfigureAwait(true);
    }

    [Fact]
    public async Task AResendWithoutAPendingExpiredOrConfirmedChangeAnswers400NotPending()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount none = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-none@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount expired = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-expired@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount confirmed = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-confirmed@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, expired.AccountId, "expired-new@example.test", codeAge: AccountEmailChange.Lifetime).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, confirmed.AccountId, "confirmed-new@example.test", EmailChangeState.Confirmed, codeAge: TimeSpan.FromMinutes(2)).ConfigureAwait(true);

        foreach (SeededAccount account in new[] { none, expired, confirmed })
        {
            using HttpResponseMessage response = await account.Session.PostAsync(EmailChangeFlow.ResendPath, body: null).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "emailChange.notPending").ConfigureAwait(true);
        }

        await EmailChangeFlow.AssertQueuedAsync(fixture, 0).ConfigureAwait(true);
    }

    [Fact]
    public async Task AResendAfterFiveFailuresAnswers400NotPending()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-attempts@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, "attempts-new@example.test", code: "042917", codeAge: TimeSpan.FromSeconds(61)).ConfigureAwait(true);
        await SetFailedAttemptsAsync(fixture, AccountEmailChange.MaxFailedAttempts).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.PostAsync(EmailChangeFlow.ResendPath, body: null).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "emailChange.notPending").ConfigureAwait(true);
    }

    [Fact]
    public async Task ResendsStayWithinThePerAddressMessageBudgetWhileTheAnswerStaysTheSame()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-budget@example.test", platformAdministrator: false).ConfigureAwait(true);
        using HttpResponseMessage first = await EmailChangeFlow.RequestAsync(fixture, account, "budget-target@example.test").ConfigureAwait(true);
        List<HttpStatusCode> statuses = [first.StatusCode];

        for (int attempt = 0; attempt < 3; attempt++)
        {
            fixture.Time.Advance(AccountEmailChange.ResendInterval);
            using HttpResponseMessage response = await account.Session.PostAsync(EmailChangeFlow.ResendPath, body: null).ConfigureAwait(true);
            statuses.Add(response.StatusCode);
        }

        Assert.All(statuses, status => Assert.Equal(HttpStatusCode.Accepted, status));
        await EmailChangeFlow.AssertQueuedAsync(fixture, 3).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAnonymousResendGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.PostAsync(EmailChangeFlow.ResendPath, body: null).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    private static async Task SetFailedAttemptsAsync(IntegrationFixture fixture, int attempts)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.AccountEmailChanges
                .ExecuteUpdateAsync(setters => setters.SetProperty(change => change.FailedAttempts, attempts), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }
}