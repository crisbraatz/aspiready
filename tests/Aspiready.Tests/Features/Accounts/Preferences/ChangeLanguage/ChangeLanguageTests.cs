using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Preferences.ChangeLanguage;

[Trait("Category", "Integration")]
public sealed class ChangeLanguageTests : IAsyncLifetime
{
    private const string Path = "/api/account/language";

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
    [InlineData("pt-BR")]
    [InlineData("es")]
    [InlineData("en")]
    public async Task ASupportedLanguageIsStoredAndAudited(string language)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "language-self@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { language }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account stored = await platform.Users.AsNoTracking().SingleAsync(candidate => candidate.Id == account.AccountId, cancellationToken).ConfigureAwait(true);
            AuditEntry entry = await platform.AuditEntries.AsNoTracking().SingleAsync(candidate => candidate.Action == AuditActions.AccountLanguageChanged, cancellationToken).ConfigureAwait(true);

            Assert.Equal(language, stored.Language);
            Assert.Equal(1, stored.ProfileVersion);
            Assert.Equal(account.AccountId, entry.ActorAccountId);
            Assert.Equal(account.AccountId, entry.SubjectId);
            Assert.Null(entry.OrganizationId);
        }
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("")]
    [InlineData("PT-br")]
    public async Task AnUnsupportedLanguageAnswers400AndChangesNothing(string language)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "language-invalid@example.test", platformAdministrator: false).ConfigureAwait(true);
        string before = await LanguageAsync(fixture, account.AccountId).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { language }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "account.language.unsupported").ConfigureAwait(true);
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("language", out _));
        Assert.Equal(before, await LanguageAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.AccountLanguageChanged, TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task InASingleLanguageInstallationOnlyTheConfiguredLanguageIsAccepted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["Localization:Mode"] = "single", ["Localization:Language"] = "es" });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "language-single@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage other = await account.Session.RequestAsync(HttpMethod.Put, Path, new { language = "pt-BR" }).ConfigureAwait(true);
            using HttpResponseMessage configured = await account.Session.RequestAsync(HttpMethod.Put, Path, new { language = "es" }).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(other, HttpStatusCode.BadRequest, "account.language.unsupported").ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.NoContent, configured.StatusCode);
            Assert.Equal("es", await LanguageAsync(fixture, account.AccountId).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task OnlyTheSignedInAccountChanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "language-actor@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "language-other@example.test", platformAdministrator: false).ConfigureAwait(true);
        string otherBefore = await LanguageAsync(fixture, other.AccountId).ConfigureAwait(true);
        string chosen = string.Equals(otherBefore, "es", StringComparison.Ordinal) ? "pt-BR" : "es";

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { language = chosen }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(chosen, await LanguageAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(otherBefore, await LanguageAsync(fixture, other.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAnonymousRequestGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.RequestAsync(HttpMethod.Put, Path, new { language = "es" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task ARequestWithoutTheAntiforgeryTokenAnswers400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "language-csrf@example.test", platformAdministrator: false).ConfigureAwait(true);
        string before = await LanguageAsync(fixture, account.AccountId).ConfigureAwait(true);
        string chosen = string.Equals(before, "es", StringComparison.Ordinal) ? "pt-BR" : "es";

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, new { language = chosen }, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Equal(before, await LanguageAsync(fixture, account.AccountId).ConfigureAwait(true));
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
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "language-limited@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage first = await account.Session.RequestAsync(HttpMethod.Put, Path, new { language = "es" }).ConfigureAwait(true);
            using HttpResponseMessage limited = await account.Session.RequestAsync(HttpMethod.Put, Path, new { language = "en" }).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(limited.Headers.Contains("Retry-After"));
        }
    }

    private static async Task<string> LanguageAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.AsNoTracking().Where(candidate => candidate.Id == accountId).Select(candidate => candidate.Language).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}