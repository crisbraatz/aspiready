using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Tests.Features.Platform.Accounts;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Accounts.Recovery.StartRecovery;

[Trait("Category", "Integration")]
public sealed class StartRecoveryTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await RecoveryFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task EveryKindOfAddressGetsTheSameAnswerTheSameCookieAttributesAndOneQueuedMessage()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid active = await RecoveryFlow.CreateAccountAsync(api, fixture, "active@example.test").ConfigureAwait(true);
        Guid blocked = await RecoveryFlow.CreateAccountAsync(api, fixture, "blocked@example.test", AccountStatus.Blocked).ConfigureAwait(true);
        Guid unconfirmed = await RecoveryFlow.CreateAccountAsync(api, fixture, "unconfirmed@example.test", emailConfirmed: false).ConfigureAwait(true);
        string[] addresses = ["active@example.test", "blocked@example.test", "unconfirmed@example.test", "nobody@example.test"];
        List<(HttpStatusCode Status, string Body, string[] HeaderNames, string CookieAttributes)> answers = [];

        foreach (string address in addresses)
        {
            answers.Add(await AnswerAsync(api, address).ConfigureAwait(true));
        }

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Accepted, answer.Status));
        _ = Assert.Single(answers.Select(answer => answer.Body).Distinct(StringComparer.Ordinal));
        _ = Assert.Single(answers.Select(answer => string.Join(',', answer.HeaderNames)).Distinct(StringComparer.Ordinal));
        _ = Assert.Single(answers.Select(answer => answer.CookieAttributes).Distinct(StringComparer.Ordinal));
        Assert.Contains("httponly", answers[0].CookieAttributes, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", answers[0].CookieAttributes, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", answers[0].CookieAttributes, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("max-age=900", answers[0].CookieAttributes, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", answers[0].CookieAttributes, StringComparison.OrdinalIgnoreCase);
        await RecoveryFlow.AssertQueuedCodeEmailsAsync(fixture, addresses.Length).ConfigureAwait(true);

        IReadOnlyList<AccountRecovery> rows = await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true);

        Assert.Equal(new Guid?[] { active, blocked, unconfirmed, null }.Order(), rows.Select(row => row.AccountId).Order());
        Assert.All(rows, row => Assert.Equal(RecoveryStage.ProofPending, row.Stage));
        Assert.Equal(4, rows.Select(row => row.EmailHash).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task ABlockedAccountThroughThePlatformAnswersExactlyLikeAnUnknownAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid blocked = await RecoveryFlow.CreateAccountAsync(api, fixture, "blocked-by-platform@example.test").ConfigureAwait(true);
        await PlatformAccountChangeSupport.BlockThroughThePlatformAsync(fixture, administrator, blocked).ConfigureAwait(true);

        (HttpStatusCode blockedStatus, string blockedBody, string[] blockedHeaders, string blockedCookie) = await AnswerAsync(api, "blocked-by-platform@example.test").ConfigureAwait(true);
        (HttpStatusCode unknownStatus, string unknownBody, string[] unknownHeaders, string unknownCookie) = await AnswerAsync(api, "nobody@example.test").ConfigureAwait(true);

        Assert.Equal(unknownStatus, blockedStatus);
        Assert.Equal(unknownBody, blockedBody);
        Assert.Equal(unknownHeaders, blockedHeaders);
        Assert.Equal(unknownCookie, blockedCookie);
    }

    [Fact]
    public async Task TheResponseCarriesTheResendAndExpiryTimes()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        _ = await RecoveryFlow.CreateAccountAsync(api, fixture, "active@example.test").ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await RecoveryFlow.StartAsync(session, "  Active@Example.Test ").ConfigureAwait(true);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(fixture.Time.GetStorableUtcNow() + TimeSpan.FromSeconds(60), body.RootElement.GetProperty("resendAvailableAt").GetDateTimeOffset());
        Assert.Equal(fixture.Time.GetStorableUtcNow() + TimeSpan.FromMinutes(15), body.RootElement.GetProperty("expiresAt").GetDateTimeOffset());
        _ = Assert.NotNull((await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().AccountId);
    }

    [Fact]
    public async Task TheFourthStartForOneAddressInTheWindowQueuesNothingAndAnswersTheSame()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        _ = await RecoveryFlow.CreateAccountAsync(api, fixture, "active@example.test").ConfigureAwait(true);
        List<(HttpStatusCode Status, string Body)> answers = [];

        for (int attempt = 0; attempt < 4; attempt++)
        {
            using ApiSession session = new(api, clientAddress: $"203.0.113.{10 + attempt}");
            using HttpResponseMessage response = await RecoveryFlow.StartAsync(session, "active@example.test").ConfigureAwait(true);

            answers.Add((response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)));
        }

        await RecoveryFlow.AssertQueuedCodeEmailsAsync(fixture, 3).ConfigureAwait(true);

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Accepted, answer.Status));
        _ = Assert.Single(answers.Select(answer => answer.Body).Distinct(StringComparer.Ordinal));
        Assert.Equal(4, (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("Ana <ana@example.test>")]
    public async Task AddressesThatAreNotValidAnswerEmailFormatAndCreateNothing(string? email)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        _ = await RecoveryFlow.CreateAccountAsync(api, fixture, "active@example.test").ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await RecoveryFlow.StartAsync(session, email).ConfigureAwait(true);

        using JsonDocument body = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.email.format").ConfigureAwait(true);
        Assert.Equal(["recovery.email.format"], body.RootElement.GetProperty("errors").GetProperty("email").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Null(session.CookieValue(RecoveryFlow.Cookie));
        Assert.Empty(await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true));
        await RecoveryFlow.AssertQueuedCodeEmailsAsync(fixture, 0).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAddressLongerThanTheLimitIsRejectedWithoutBeingHashed()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        _ = await RecoveryFlow.CreateAccountAsync(api, fixture, "active@example.test").ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await RecoveryFlow.StartAsync(session, new string('a', 250) + "@example.test").ConfigureAwait(true);

        using JsonDocument body = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.email.format").ConfigureAwait(true);
        Assert.Empty(await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task StartingAgainReplacesTheRecoveryOfThePreviousCookie()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        _ = await RecoveryFlow.CreateAccountAsync(api, fixture, "active@example.test").ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        Guid first = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().Id;

        using HttpResponseMessage response = await RecoveryFlow.StartAsync(session, "nobody@example.test").ConfigureAwait(true);

        AccountRecovery second = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.NotEqual(first, second.Id);
        Assert.Null(second.AccountId);
    }

    [Fact]
    public async Task StartingWithoutAnAntiforgeryTokenIsRejectedAndNothingIsCreated()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        _ = await RecoveryFlow.CreateAccountAsync(api, fixture, "active@example.test").ConfigureAwait(true);
        using ApiSession session = new(api);
        await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync(RecoveryFlow.Path, new { email = "active@example.test" }, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument body = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Empty(await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task NeitherTheAddressNorItsHashAppearsInTheLogs()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        _ = await RecoveryFlow.CreateAccountAsync(api, fixture, "active@example.test").ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);

        AccountRecovery row = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();

        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains("active@example.test", StringComparison.OrdinalIgnoreCase) || message.Contains(row.EmailHash, StringComparison.Ordinal));
    }

    private static async Task<(HttpStatusCode Status, string Body, string[] HeaderNames, string CookieAttributes)> AnswerAsync(ApiFactory api, string address)
    {
        using ApiSession session = new(api);
        using HttpResponseMessage response = await RecoveryFlow.StartAsync(session, address).ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        string[] headerNames = [.. response.Headers.Select(header => header.Key).Concat(response.Content.Headers.Select(header => header.Key)).Order(StringComparer.Ordinal)];
        string cookie = session.LastSetCookies.Single(value => value.StartsWith(RecoveryFlow.Cookie + "=", StringComparison.Ordinal));

        return (response.StatusCode, body, headerNames, cookie[cookie.IndexOf(';', StringComparison.Ordinal)..]);
    }
}