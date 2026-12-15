using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Preferences.ChangeAppearance;

[Trait("Category", "Integration")]
public sealed class ChangeAppearanceTests : IAsyncLifetime
{
    private const string Path = "/api/account/appearance";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("Dark", AccountAppearance.Dark)]
    [InlineData("Light", AccountAppearance.Light)]
    [InlineData("System", AccountAppearance.System)]
    public async Task ASupportedAppearanceIsStoredAndAudited(string appearance, AccountAppearance expected)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "appearance-self@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { appearance }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account stored = await platform.Users.AsNoTracking().SingleAsync(candidate => candidate.Id == account.AccountId, cancellationToken).ConfigureAwait(true);
            AuditEntry entry = await platform.AuditEntries.AsNoTracking().SingleAsync(candidate => candidate.Action == AuditActions.AccountAppearanceChanged, cancellationToken).ConfigureAwait(true);

            Assert.Equal(expected, stored.Appearance);
            Assert.Equal(1, stored.ProfileVersion);
            Assert.Equal(account.AccountId, entry.ActorAccountId);
            Assert.Equal(account.AccountId, entry.SubjectId);
            Assert.Null(entry.OrganizationId);
        }
    }

    [Theory]
    [InlineData("Sepia")]
    [InlineData("dark")]
    [InlineData("1")]
    [InlineData("")]
    public async Task AnUnsupportedAppearanceAnswers400AndChangesNothing(string appearance)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "appearance-invalid@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { appearance }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "account.appearance.unsupported").ConfigureAwait(true);
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("appearance", out _));
        Assert.Equal(AccountAppearance.System, await AppearanceAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.AccountAppearanceChanged, TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task OnlyTheSignedInAccountChanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "appearance-actor@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "appearance-other@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { appearance = "Dark" }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(AccountAppearance.Dark, await AppearanceAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(AccountAppearance.System, await AppearanceAsync(fixture, other.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAnonymousRequestGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.RequestAsync(HttpMethod.Put, Path, new { appearance = "Dark" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task ARequestWithoutTheAntiforgeryTokenAnswers400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "appearance-csrf@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { appearance = "Dark" }, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Equal(AccountAppearance.System, await AppearanceAsync(fixture, account.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task ChangesShareAPerAccountLimit()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:ProfileChanges:PermitLimit"] = "1",
            ["RateLimiting:ProfileChanges:Window"] = "00:00:30",
        });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "appearance-limited@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage first = await account.Session.RequestAsync(HttpMethod.Put, Path, new { appearance = "Dark" }).ConfigureAwait(true);
            using HttpResponseMessage limited = await account.Session.RequestAsync(HttpMethod.Put, Path, new { appearance = "Light" }).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(limited.Headers.Contains("Retry-After"));
        }
    }

    private static async Task<AccountAppearance> AppearanceAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.AsNoTracking().Where(candidate => candidate.Id == accountId).Select(candidate => candidate.Appearance).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}