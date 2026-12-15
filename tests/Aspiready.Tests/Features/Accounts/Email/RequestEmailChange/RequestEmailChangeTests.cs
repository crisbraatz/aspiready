using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Email;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Email.RequestEmailChange;

[Trait("Category", "Integration")]
public sealed class RequestEmailChangeTests : IAsyncLifetime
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
    public async Task FreeTakenBlockedAndFormerAddressesGetTheSameAnswerAndTheSameWork()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount requester = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "requester@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await PlatformScope.CreateAccountAsync(api.Services, "taken@example.test").ConfigureAwait(true);
        Guid blocked = await PlatformScope.CreateAccountAsync(api.Services, "blocked@example.test").ConfigureAwait(true);
        Guid former = await PlatformScope.CreateAccountAsync(api.Services, "former@example.test").ConfigureAwait(true);
        await SetStatusAsync(fixture, blocked, AccountStatus.Blocked).ConfigureAwait(true);
        await EraseAsync(fixture, former).ConfigureAwait(true);
        string[] addresses = ["free@example.test", "taken@example.test", "blocked@example.test", "former@example.test"];
        bool[] expectedInUse = [false, true, true, false];
        List<(HttpStatusCode Status, string Body, string[] HeaderNames)> answers = [];

        for (int index = 0; index < addresses.Length; index++)
        {
            using HttpResponseMessage response = await EmailChangeFlow.RequestAsync(fixture, requester, addresses[index]).ConfigureAwait(true);
            answers.Add((response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true), [.. response.Headers.Select(header => header.Key).Order(StringComparer.Ordinal)]));

            AccountEmailChange row = Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));

            Assert.Equal(expectedInUse[index], row.AddressInUse);
            Assert.Equal(EmailChangeState.CodePending, row.State);
            Assert.Null(row.CodeHash);
        }

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Accepted, answer.Status));
        _ = Assert.Single(answers.Select(answer => answer.Body).Distinct(StringComparer.Ordinal));
        _ = Assert.Single(answers.Select(answer => string.Join(',', answer.HeaderNames)).Distinct(StringComparer.Ordinal));
        await EmailChangeFlow.AssertQueuedAsync(fixture, addresses.Length).ConfigureAwait(true);
    }

    [Fact]
    public async Task ARequestStoresOneRowWithoutACodeAuditsItWithIdsOnlyAndLeavesTheAccountUnchanged()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "before@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await EmailChangeFlow.RequestAsync(fixture, account, "  After@Example.test ").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
        Assert.Equal(fixture.Time.GetStorableUtcNow() + AccountEmailChange.ResendInterval, body.RootElement.GetProperty("resendAvailableAt").GetDateTimeOffset());
        Assert.Equal(fixture.Time.GetStorableUtcNow() + AccountEmailChange.Lifetime, body.RootElement.GetProperty("expiresAt").GetDateTimeOffset());

        AccountEmailChange row = Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
        Account stored = await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true);

        Assert.Equal("After@Example.test", row.NewEmail);
        Assert.Equal("AFTER@EXAMPLE.TEST", row.NormalizedNewEmail);
        Assert.Equal(account.AccountId, row.AccountId);
        Assert.Equal(stored.Language, row.Language);
        Assert.Equal(fixture.Time.GetStorableUtcNow() + AccountEmailChange.Lifetime, row.ExpiresAt);
        Assert.Equal("before@example.test", stored.Email);
        Assert.Equal("before@example.test", stored.UserName);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AuditEntry entry = await platform.AuditEntries.AsNoTracking().SingleAsync(candidate => candidate.Action == AuditActions.EmailChangeRequested, cancellationToken).ConfigureAwait(true);

            Assert.Equal(account.AccountId, entry.ActorAccountId);
            Assert.Equal(account.AccountId, entry.SubjectId);
            Assert.Null(entry.OrganizationId);
        }

        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains("after@example.test", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ANewRequestReplacesThePendingOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "replace@example.test", platformAdministrator: false).ConfigureAwait(true);
        using HttpResponseMessage first = await EmailChangeFlow.RequestAsync(fixture, account, "first@example.test").ConfigureAwait(true);
        Guid firstId = Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true)).Id;

        using HttpResponseMessage second = await EmailChangeFlow.RequestAsync(fixture, account, "second@example.test").ConfigureAwait(true);

        AccountEmailChange row = Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.NotEqual(firstId, row.Id);
        Assert.Equal("second@example.test", row.NewEmail);
    }

    [Fact]
    public async Task AMissingGrantAnswers403AndAnInvalidOneIsRefusedWithoutAnyChange()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "grants@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "grants-other@example.test", platformAdministrator: false).ConfigureAwait(true);
        Guid otherAction = await GrantFlow.SeedGrantedAsync(fixture, account.AccountId, SensitiveOperations.RecoveryKeyRegenerate, account.AccountId.ToString()).ConfigureAwait(true);
        Guid otherAccount = await EmailChangeFlow.GrantAsync(fixture, other.AccountId).ConfigureAwait(true);

        using HttpResponseMessage missing = await account.Session.PostAsync(EmailChangeFlow.Path, new { email = "new@example.test" }).ConfigureAwait(true);
        using HttpResponseMessage unknown = await EmailChangeFlow.RequestAsync(fixture, account, "new@example.test", Guid.NewGuid()).ConfigureAwait(true);
        using HttpResponseMessage wrongAction = await EmailChangeFlow.RequestAsync(fixture, account, "new@example.test", otherAction).ConfigureAwait(true);
        using HttpResponseMessage foreign = await EmailChangeFlow.RequestAsync(fixture, account, "new@example.test", otherAccount).ConfigureAwait(true);

        using JsonDocument required = await ProblemAssert.HoldsAsync(missing, HttpStatusCode.Forbidden, "grant.required").ConfigureAwait(true);
        using JsonDocument unknownProblem = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        using JsonDocument wrongActionProblem = await ProblemAssert.HoldsAsync(wrongAction, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        using JsonDocument foreignProblem = await ProblemAssert.HoldsAsync(foreign, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.Empty(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, otherAccount).ConfigureAwait(true)).State);
        await EmailChangeFlow.AssertQueuedAsync(fixture, 0).ConfigureAwait(true);
    }

    [Fact]
    public async Task AGrantWorksOnceAndAReplayIsRefused()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "replay@example.test", platformAdministrator: false).ConfigureAwait(true);
        Guid grantId = await EmailChangeFlow.GrantAsync(fixture, account.AccountId).ConfigureAwait(true);

        using HttpResponseMessage first = await EmailChangeFlow.RequestAsync(fixture, account, "first@example.test", grantId).ConfigureAwait(true);
        using HttpResponseMessage replay = await EmailChangeFlow.RequestAsync(fixture, account, "second@example.test", grantId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(replay, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.Equal("first@example.test", Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true)).NewEmail);
        Assert.Equal(GrantState.Consumed, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-address")]
    [InlineData("Ana <ana@example.test>")]
    [InlineData("ana@example.test\r\nBcc: spy@example.test")]
    [InlineData("ana@example.test, spy@example.test")]
    public async Task AnInvalidAddressAnswers400OnTheEmailFieldAndKeepsTheGrant(string email)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "format@example.test", platformAdministrator: false).ConfigureAwait(true);
        Guid grantId = await EmailChangeFlow.GrantAsync(fixture, account.AccountId).ConfigureAwait(true);

        using HttpResponseMessage response = await EmailChangeFlow.RequestAsync(fixture, account, email, grantId).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "emailChange.email.format").ConfigureAwait(true);
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("email", out _));
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
        Assert.Empty(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAddressLongerThan256CharactersAnswers400AndTheLimitIsAccepted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "length@example.test", platformAdministrator: false).ConfigureAwait(true);
        string tooLong = new string('a', 245) + "@example.test";
        string longest = new string('b', 64) + "@" + new string('c', 63) + "." + new string('d', 63) + "." + new string('e', 56) + ".test";

        using HttpResponseMessage rejected = await EmailChangeFlow.RequestAsync(fixture, account, tooLong).ConfigureAwait(true);
        using HttpResponseMessage accepted = await EmailChangeFlow.RequestAsync(fixture, account, longest).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.BadRequest, "emailChange.email.format").ConfigureAwait(true);
        Assert.True(longest.Length <= 256);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
    }

    [Theory]
    [InlineData("current@example.test")]
    [InlineData("CURRENT@Example.TEST")]
    public async Task TheCurrentAddressAnswers400SameAddressAndKeepsTheGrant(string email)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "current@example.test", platformAdministrator: false).ConfigureAwait(true);
        Guid grantId = await EmailChangeFlow.GrantAsync(fixture, account.AccountId).ConfigureAwait(true);

        using HttpResponseMessage response = await EmailChangeFlow.RequestAsync(fixture, account, email, grantId).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "emailChange.sameAddress").ConfigureAwait(true);
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("email", out _));
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
        Assert.Empty(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task OnlyThreeMessagesPerAddressAndHourAreQueuedWhileTheAnswerStaysTheSame()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "budget@example.test", platformAdministrator: false).ConfigureAwait(true);
        List<string> bodies = [];

        for (int attempt = 0; attempt < 4; attempt++)
        {
            using HttpResponseMessage response = await EmailChangeFlow.RequestAsync(fixture, account, "budget-target@example.test").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            bodies.Add(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
        }

        _ = Assert.Single(bodies.Distinct(StringComparer.Ordinal));
        await EmailChangeFlow.AssertQueuedAsync(fixture, 3).ConfigureAwait(true);
        _ = Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task RequestsWithAnInvalidGrantDoNotSpendTheBudgetOfTheAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "unspent@example.test", platformAdministrator: false).ConfigureAwait(true);

        for (int attempt = 0; attempt < 4; attempt++)
        {
            using HttpResponseMessage refused = await EmailChangeFlow.RequestAsync(fixture, account, "unspent-target@example.test", Guid.NewGuid()).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(refused, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        }

        using HttpResponseMessage accepted = await EmailChangeFlow.RequestAsync(fixture, account, "unspent-target@example.test").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        await EmailChangeFlow.AssertQueuedAsync(fixture, 1).ConfigureAwait(true);
    }

    [Fact]
    public async Task ARequestWhileTheNoticeOfAConfirmedChangeIsPendingAnswers429AndKeepsTheGrant()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "pending-notice@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, "confirmed@example.test", EmailChangeState.Confirmed).ConfigureAwait(true);
        Guid grantId = await EmailChangeFlow.GrantAsync(fixture, account.AccountId).ConfigureAwait(true);

        using HttpResponseMessage response = await EmailChangeFlow.RequestAsync(fixture, account, "another@example.test", grantId).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
        Assert.True(response.Headers.Contains("Retry-After"));
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
        Assert.Equal(EmailChangeState.Confirmed, Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task RequestsShareAPerAccountLimit()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:EmailChangeRequests:PermitLimit"] = "2",
            ["RateLimiting:EmailChangeRequests:Window"] = "00:00:30",
        });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "limited@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage first = await EmailChangeFlow.RequestAsync(fixture, account, "one@example.test").ConfigureAwait(true);
            using HttpResponseMessage second = await EmailChangeFlow.RequestAsync(fixture, account, "two@example.test").ConfigureAwait(true);
            using HttpResponseMessage limited = await EmailChangeFlow.RequestAsync(fixture, account, "three@example.test").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
            Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(limited.Headers.Contains("Retry-After"));
        }
    }

    [Fact]
    public async Task AnAnonymousRequestGets401AndAMissingAntiforgeryTokenGets400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "csrf@example.test", platformAdministrator: false).ConfigureAwait(true);
        Guid grantId = await EmailChangeFlow.GrantAsync(fixture, account.AccountId).ConfigureAwait(true);

        using HttpResponseMessage unauthenticated = await anonymous.PostAsync(EmailChangeFlow.Path, new { grantId, email = "new@example.test" }).ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await account.Session.PostAsync(EmailChangeFlow.Path, new { grantId, email = "new@example.test" }, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument unauthenticatedProblem = await ProblemAssert.HoldsAsync(unauthenticated, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        using JsonDocument withoutTokenProblem = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Empty(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
    }

    private static async Task SetStatusAsync(IntegrationFixture fixture, Guid accountId, AccountStatus status)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Users
                .Where(account => account.Id == accountId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Status, status), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static async Task EraseAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Users
                .Where(account => account.Id == accountId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(account => account.Status, AccountStatus.Deleted)
                        .SetProperty(account => account.Email, (string?)null)
                        .SetProperty(account => account.NormalizedEmail, (string?)null)
                        .SetProperty(account => account.UserName, (string?)null)
                        .SetProperty(account => account.NormalizedUserName, (string?)null),
                    TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }
}