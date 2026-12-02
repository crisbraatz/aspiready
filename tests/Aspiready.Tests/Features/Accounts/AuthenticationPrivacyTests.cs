using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts;

[Trait("Category", "Integration")]
public sealed class AuthenticationPrivacyTests : IAsyncLifetime
{
    private const string SignInAddress = "198.51.100.77";

    private const string DeviceAddress = "198.51.100.78";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task EnrollmentSignInWithTotpDisablingAndEndingSessionsLeaveNoPersonalDataSecretsOrTokensInLogsOrAuditRows()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession device = new(api, DeviceAddress);
        using ApiSession session = await SessionSeed.SignedInAsync(api, await SessionSeed.StartAsync(fixture, account.AccountId).ConfigureAwait(true)).ConfigureAwait(true);
        DateTimeOffset anchor = DateTimeOffset.UtcNow;
        List<string> sensitive = [];

        Guid enableGrant = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable, signCount: 1).ConfigureAwait(true);
        using HttpResponseMessage start = await TotpFlow.StartAsync(session, enableGrant).ConfigureAwait(true);
        using JsonDocument enrollment = JsonDocument.Parse(await start.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        string key = (await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true))!;
        string qrCode = enrollment.RootElement.GetProperty("qrCode").GetString()!;
        string enrollmentCode = Code(key, anchor, 0);
        sensitive.AddRange([key, enrollment.RootElement.GetProperty("manualKey").GetString()!, qrCode, qrCode["data:image/svg+xml;base64,".Length..], enrollmentCode]);
        using HttpResponseMessage confirm = await TotpFlow.ConfirmAsync(session, enableGrant, enrollmentCode).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        using ApiSession challenge = await SignInFlow.StartChallengeAsync(api, account, signCount: 2, SignInAddress).ConfigureAwait(true);
        string challengeCookie = challenge.CookieValue(SignInFlow.ChallengeCookie)!;
        using HttpResponseMessage wrong = await SignInFlow.PostCodeAsync(challenge, TotpSeed.WrongCode(key)).ConfigureAwait(true);
        string signInCode = Code(key, anchor, 1);
        using HttpResponseMessage signedIn = await SignInFlow.PostCodeAsync(challenge, signInCode).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, signedIn.StatusCode);
        sensitive.AddRange([challengeCookie, signInCode, challenge.CookieValue(SignInFlow.SessionCookie)!, challenge.CookieValue(ApiSession.AntiforgeryCookie)!]);

        (Guid disableGrant, string options) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpDisable).ConfigureAwait(true);
        string credential = account.Authenticator.Get(options, account.AccountId.ToString(), signCount: 3);
        using HttpResponseMessage passkey = await GrantFlow.PasskeyAsync(session, disableGrant, credential).ConfigureAwait(true);
        string disableCode = Code(key, anchor, 2);
        using HttpResponseMessage code = await GrantFlow.CodeAsync(session, disableGrant, disableCode).ConfigureAwait(true);
        using HttpResponseMessage disabled = await TotpFlow.DisableAsync(session, disableGrant).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        using JsonDocument optionsDocument = JsonDocument.Parse(options);
        sensitive.AddRange([credential, optionsDocument.RootElement.GetProperty("challenge").GetString()!, disableCode, session.CookieValue(SignInFlow.SessionCookie)!, session.CookieValue(ApiSession.AntiforgeryCookie)!]);

        using HttpResponseMessage endOthers = await session.PostAsync("/api/account/sessions/end-others", body: null).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, endOthers.StatusCode);
        using HttpResponseMessage signOut = await challenge.PostAsync("/api/auth/sign-out", body: null).ConfigureAwait(true);

        (string email, string name) = await IdentityOfAsync(fixture, account.AccountId).ConfigureAwait(true);
        List<string> personal = [email, name, SignInAddress, DeviceAddress];

        AssertNoneIn([.. fixture.Logs.Messages], [.. sensitive, .. personal]);
        AssertNoneIn(await AuditTextAsync(fixture).ConfigureAwait(true), [.. sensitive, .. personal]);
    }

    private static string Code(string key, DateTimeOffset anchor, int steps)
    {
        return TotpGenerator.Generate(key, anchor.AddSeconds(steps * TotpGenerator.StepSeconds));
    }

    private static void AssertNoneIn(IReadOnlyList<string> haystack, IReadOnlyList<string> needles)
    {
        Assert.NotEmpty(haystack);

        foreach (string needle in needles.Where(value => !string.IsNullOrEmpty(value)))
        {
            Assert.DoesNotContain(haystack, entry => entry.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static async Task<(string Email, string Name)> IdentityOfAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            var identity = await platform.Users.AsNoTracking().Where(account => account.Id == accountId).Select(account => new { account.Email, account.Name }).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            return (identity.Email!, identity.Name);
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