using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts.Profile.Photo;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts;

[Trait("Category", "Integration")]
public sealed class ProfilePrivacyTests : IAsyncLifetime
{
    private const string Email = "priscila.privada@example.test";

    private const string Name = "Priscila Privada";

    private const string Renamed = "Priscila Renomeada";

    private const string NewEmail = "fresh.address@example.test";

    private const string TakenEmail = "taken.address@example.test";

    private const string Code = "042917";

    public async ValueTask InitializeAsync()
    {
        await EmailChangeFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
        await AccountDeletionFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task NamePhotoAndPreferencesLeaveNoNamesAddressesObjectKeysOrTokensInLogsTracesOrAuditRows()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, Email, platformAdministrator: false, name: Name).ConfigureAwait(true);
        using TraceCapture traces = new();

        using HttpResponseMessage rename = await account.Session.RequestAsync(HttpMethod.Put, "/api/account/name", new { name = Renamed }, ifMatch: "1").ConfigureAwait(true);
        using HttpResponseMessage upload = await LogoRequests.UploadToAsync(account, "/api/account/photo", LogoRequests.Png(), "2").ConfigureAwait(true);
        using JsonDocument uploaded = JsonDocument.Parse(await upload.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Guid objectId = uploaded.RootElement.GetProperty("photoVersion").GetGuid();
        using HttpResponseMessage photo = await account.Session.GetAsync($"/api/accounts/{account.AccountId}/photo?v={objectId}").ConfigureAwait(true);
        using HttpResponseMessage language = await account.Session.RequestAsync(HttpMethod.Put, "/api/account/language", new { language = "pt-BR" }).ConfigureAwait(true);
        using HttpResponseMessage appearance = await account.Session.RequestAsync(HttpMethod.Put, "/api/account/appearance", new { appearance = "Dark" }).ConfigureAwait(true);
        string version = await VersionAsync(account).ConfigureAwait(true);
        using HttpResponseMessage removal = await account.Session.RequestAsync(HttpMethod.Delete, "/api/account/photo", ifMatch: version).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, rename.StatusCode);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        Assert.Equal(HttpStatusCode.OK, photo.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, language.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, appearance.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, removal.StatusCode);
        string[] sensitive = [Email, Name, Renamed, AccountPhoto.ObjectKey(account.AccountId, objectId), $"photo/{objectId:N}", account.Session.CookieValue(SignInFlow.SessionCookie)!, account.Session.CookieValue(ApiSession.AntiforgeryCookie)!];

        AssertNoneIn([.. fixture.Logs.Messages], sensitive);
        AssertNoneIn(await AuditTextAsync(fixture).ConfigureAwait(true), sensitive);
        AssertNoneIn(traces.Values, sensitive);
        Assert.NotEmpty(traces.Values);
    }

    [Fact]
    public async Task ChangingTheEmailLeavesNoAddressesNamesOrCodesInLogsTracesOrAuditRows()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, Email, platformAdministrator: false, name: Name).ConfigureAwait(true);
        _ = await PlatformScope.CreateAccountAsync(api.Services, TakenEmail).ConfigureAwait(true);
        using TraceCapture traces = new();

        using HttpResponseMessage taken = await EmailChangeFlow.RequestAsync(fixture, account, TakenEmail).ConfigureAwait(true);
        using HttpResponseMessage cancelTaken = await account.Session.RequestAsync(HttpMethod.Delete, EmailChangeFlow.Path).ConfigureAwait(true);
        using HttpResponseMessage free = await EmailChangeFlow.RequestAsync(fixture, account, NewEmail).ConfigureAwait(true);
        using HttpResponseMessage cancel = await account.Session.RequestAsync(HttpMethod.Delete, EmailChangeFlow.Path).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewEmail, code: Code).ConfigureAwait(true);
        using HttpResponseMessage wrong = await account.Session.PostAsync(EmailChangeFlow.ConfirmationPath, new { code = "111111" }).ConfigureAwait(true);
        using HttpResponseMessage resend = await account.Session.PostAsync(EmailChangeFlow.ResendPath, body: null).ConfigureAwait(true);
        using HttpResponseMessage confirmed = await account.Session.PostAsync(EmailChangeFlow.ConfirmationPath, new { code = Code }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Accepted, taken.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, cancelTaken.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, free.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, resend.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
        string[] sensitive = [Email, NewEmail, TakenEmail, Name, Code, "111111", account.Session.CookieValue(SignInFlow.SessionCookie)!, account.Session.CookieValue(ApiSession.AntiforgeryCookie)!];

        AssertNoneIn([.. fixture.Logs.Messages], sensitive);
        AssertNoneIn(await AuditTextAsync(fixture).ConfigureAwait(true), sensitive);
        AssertNoneIn(traces.Values, sensitive);
        Assert.NotEmpty(traces.Values);
    }

    [Fact]
    public async Task DeletingTheAccountLeavesNoAddressesNamesObjectKeysOrCodesInLogsTracesOrAuditRows()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount deleter = await scenario.SignInAsync(Email, MembershipRole.Member, name: Name).ConfigureAwait(true);
        await AccountDeletionFlow.SeedCredentialsAsync(fixture, api, deleter.AccountId).ConfigureAwait(true);
        Guid objectId = await AccountPhotoSeed.SetAsync(fixture, deleter.AccountId).ConfigureAwait(true);
        using TraceCapture traces = new();
        string session = deleter.Session.CookieValue(SignInFlow.SessionCookie)!;
        string antiforgery = deleter.Session.CookieValue(ApiSession.AntiforgeryCookie)!;

        using HttpResponseMessage response = await AccountDeletionFlow.DeleteAsync(fixture, deleter, Email).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        string[] sensitive = [Email, Name, "pending-address@example.test", "042917", AccountPhoto.ObjectKey(deleter.AccountId, objectId), $"photo/{objectId:N}", session, antiforgery];

        AssertNoneIn([.. fixture.Logs.Messages], sensitive);
        AssertNoneIn(await AuditTextAsync(fixture).ConfigureAwait(true), sensitive);
        AssertNoneIn(traces.Values, sensitive);
        Assert.NotEmpty(traces.Values);
    }

    private static async Task<string> VersionAsync(SeededAccount account)
    {
        using HttpResponseMessage profile = await account.Session.GetAsync("/api/account/profile").ConfigureAwait(false);

        return profile.Headers.ETag!.Tag.Trim('"');
    }

    private static void AssertNoneIn(IReadOnlyList<string> haystack, IReadOnlyList<string> needles)
    {
        Assert.NotEmpty(haystack);

        foreach (string needle in needles.Where(value => !string.IsNullOrEmpty(value)))
        {
            string? leaked = haystack.FirstOrDefault(entry => entry.Contains(needle, StringComparison.OrdinalIgnoreCase));

            Assert.True(leaked is null, $"A {needle.Length}-character value leaked into: {leaked}");
        }
    }

    private static async Task<IReadOnlyList<string>> AuditTextAsync(IntegrationFixture fixture)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            List<Core.Features.Audit.AuditEntry> entries = await platform.AuditEntries.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            return [.. entries.Select(entry => JsonSerializer.Serialize(entry))];
        }
    }
}