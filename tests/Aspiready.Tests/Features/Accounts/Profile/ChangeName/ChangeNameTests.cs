using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Profile.ChangeName;

[Trait("Category", "Integration")]
public sealed class ChangeNameTests : IAsyncLifetime
{
    private const string Path = "/api/account/name";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ChangingTheNameStoresTheCleanedNameBumpsTheVersionAndAuditsIt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "rename-self@example.test", platformAdministrator: false, name: "Before").ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "  Ana   de  Souza " }, ifMatch: "\"1\"").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account stored = await platform.Users.AsNoTracking().SingleAsync(candidate => candidate.Id == account.AccountId, cancellationToken).ConfigureAwait(true);
            AuditEntry entry = await platform.AuditEntries.AsNoTracking().SingleAsync(candidate => candidate.Action == AuditActions.AccountRenamed, cancellationToken).ConfigureAwait(true);

            Assert.Equal("Ana de Souza", stored.Name);
            Assert.Equal(2, stored.ProfileVersion);
            Assert.Equal(account.AccountId, entry.ActorAccountId);
            Assert.Equal(account.AccountId, entry.SubjectId);
            Assert.Null(entry.OrganizationId);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-number")]
    [InlineData("0")]
    [InlineData("\"5\"")]
    public async Task AMissingMalformedOrStaleVersionAnswers412AndChangesNothing(string? ifMatch)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "rename-stale@example.test", platformAdministrator: false, name: "Before").ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "After" }, ifMatch: ifMatch).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.PreconditionFailed, "account.versionMismatch").ConfigureAwait(true);
        Assert.Equal("Before", await NameAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.AccountRenamed, TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheVersionIsStaleAfterAnotherChange()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "rename-twice@example.test", platformAdministrator: false).ConfigureAwait(true);
        using HttpResponseMessage first = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "First" }, ifMatch: "1").ConfigureAwait(true);

        using HttpResponseMessage second = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "Second" }, ifMatch: "1").ConfigureAwait(true);
        using HttpResponseMessage third = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "Third" }, ifMatch: "2").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(second, HttpStatusCode.PreconditionFailed, "account.versionMismatch").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, third.StatusCode);
        Assert.Equal("Third", await NameAsync(fixture, account.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task ConcurrentChangesWithTheSameVersionLetOneWin()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "rename-race@example.test", platformAdministrator: false).ConfigureAwait(true);

        Task<HttpResponseMessage> first = account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "First" }, ifMatch: "1");
        Task<HttpResponseMessage> second = account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "Second" }, ifMatch: "1");
        HttpResponseMessage[] responses = await Task.WhenAll(first, second).ConfigureAwait(true);

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.NoContent));
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.PreconditionFailed));
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task AnEmptyOrTooLongNameAnswers400OnTheNameField()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "rename-invalid@example.test", platformAdministrator: false, name: "Before").ConfigureAwait(true);

        using HttpResponseMessage empty = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "   " }, ifMatch: "1").ConfigureAwait(true);
        using HttpResponseMessage tooLong = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = new string('a', 101) }, ifMatch: "1").ConfigureAwait(true);

        using JsonDocument required = await ProblemAssert.HoldsAsync(empty, HttpStatusCode.BadRequest, "account.name.required").ConfigureAwait(true);
        using JsonDocument tooLongProblem = await ProblemAssert.HoldsAsync(tooLong, HttpStatusCode.BadRequest, "account.name.tooLong").ConfigureAwait(true);
        Assert.True(required.RootElement.GetProperty("errors").TryGetProperty("name", out _));
        Assert.True(tooLongProblem.RootElement.GetProperty("errors").TryGetProperty("name", out _));
        Assert.Equal("Before", await NameAsync(fixture, account.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task ANameOfExactlyTheMaximumLengthIsAccepted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "rename-max@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = new string('a', AccountConfiguration.NameMaxLength) }, ifMatch: "1").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task RepeatedInnerSpacesCountOnceTowardsTheMaximumLength()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "rename-spaces@example.test", platformAdministrator: false, name: "Before").ConfigureAwait(true);
        string spaced = "Ana" + new string(' ', AccountConfiguration.NameMaxLength) + "Barros";

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = spaced }, ifMatch: "1").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("Ana Barros", await NameAsync(fixture, account.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task OnlyTheSignedInAccountChanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "rename-actor@example.test", platformAdministrator: false, name: "Actor").ConfigureAwait(true);
        using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "rename-other@example.test", platformAdministrator: false, name: "Other").ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "Changed" }, ifMatch: "1").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("Changed", await NameAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal("Other", await NameAsync(fixture, other.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAnonymousRequestGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.RequestAsync(HttpMethod.Put, Path, new { name = "Anyone" }, ifMatch: "1").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task ChangesShareAPerAccountLimit()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:ProfileChanges:PermitLimit"] = "2",
            ["RateLimiting:ProfileChanges:Window"] = "00:00:30",
        });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "rename-limited@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage first = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "One" }, ifMatch: "1").ConfigureAwait(true);
            using HttpResponseMessage second = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "Two" }, ifMatch: "2").ConfigureAwait(true);
            using HttpResponseMessage limited = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "Three" }, ifMatch: "3").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(limited.Headers.Contains("Retry-After"));
        }
    }

    [Fact]
    public async Task ARequestWithoutTheAntiforgeryTokenAnswers400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "rename-csrf@example.test", platformAdministrator: false, name: "Before").ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { name = "After" }, withAntiforgery: false, ifMatch: "1").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Equal("Before", await NameAsync(fixture, account.AccountId).ConfigureAwait(true));
    }

    private static async Task<string> NameAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.AsNoTracking().Where(candidate => candidate.Id == accountId).Select(candidate => candidate.Name).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}