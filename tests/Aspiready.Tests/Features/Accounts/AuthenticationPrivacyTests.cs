using System.Diagnostics;
using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.RecoveryKey;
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

    private const string RecoveryAddress = "198.51.100.79";

    private const string RecoveryEmail = "recovering@example.test";

    private const string RecoveryCode = "042917";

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

    [Fact]
    public async Task TheFullRecoveryFlowLeavesNoPersonalDataSecretsOrTokensInLogsTracesAuditRowsOrProblemBodiesAndEveryResponseIsNotStored()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        await RecoveryFlow.PrepareAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        (Guid accountId, string recoveryKey) = await RecoveryFlow.CreateRecoverableAccountAsync(api, fixture, RecoveryEmail).ConfigureAwait(true);
        using SoftwareAuthenticator oldAuthenticator = new();
        using SoftwareAuthenticator newAuthenticator = new();
        await RecoveryFlow.AttachPasskeyAsync(api.Services, accountId, RecoveryEmail, oldAuthenticator).ConfigureAwait(true);
        string oldTotpKey = await TotpSeed.EnableAsync(api.Services, accountId).ConfigureAwait(true);
        using TraceCapture traces = new();
        using ApiSession session = new(api, RecoveryAddress);
        List<Capture> captures = [];
        List<string> sensitive = [RecoveryCode, recoveryKey, recoveryKey.Replace("-", string.Empty, StringComparison.Ordinal), oldTotpKey];

        captures.Add(await CaptureAsync(await RecoveryFlow.StartAsync(session, RecoveryEmail).ConfigureAwait(true)).ConfigureAwait(true));
        await RecoveryFlow.IssueCodeAsync(fixture, RecoveryCode).ConfigureAwait(true);
        captures.Add(await CaptureAsync(await RecoveryFlow.ProofAsync(session, "000000", recoveryKey).ConfigureAwait(true)).ConfigureAwait(true));
        captures.Add(await CaptureAsync(await RecoveryFlow.ProofAsync(session, RecoveryCode, recoveryKey).ConfigureAwait(true)).ConfigureAwait(true));
        sensitive.Add(session.CookieValue(RecoveryFlow.Cookie)!);

        await RegisterPasskeyAsync(session, newAuthenticator, captures, sensitive).ConfigureAwait(true);
        await FinishWithTotpAndCompletionAsync(session, captures, sensitive).ConfigureAwait(true);

        List<string> personal = [RecoveryEmail, "Recovery Person", RecoveryAddress];

        Assert.All(captures, capture => Assert.Equal("no-store", capture.CacheControl));
        AssertNoneIn([.. fixture.Logs.Messages], [.. sensitive, .. personal]);
        AssertNoneIn(await AuditTextAsync(fixture).ConfigureAwait(true), [.. sensitive, .. personal]);
        AssertNoneIn(traces.Values, [.. sensitive, .. personal]);
        AssertNoneIn([.. captures.Select(capture => capture.Body).Where(body => body.Length > 0)], [.. sensitive, .. personal]);
        Assert.NotEmpty(traces.Values);
    }

    [Fact]
    public async Task RegeneratingTheRecoveryKeyLeavesNoSecretsInLogsTracesAuditRowsOrProblemBodies()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        GeneratedRecoveryKey oldKey = RecoveryKeyGenerator.Generate();
        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"AspNetUsers\" SET \"RecoveryKeyHash\" = '{oldKey.Hash}' WHERE \"Id\" = '{account.AccountId}'", TestContext.Current.CancellationToken).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, await SessionSeed.StartAsync(fixture, account.AccountId).ConfigureAwait(true)).ConfigureAwait(true);
        using TraceCapture traces = new();
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.RecoveryKeyRegenerate, signCount: 1).ConfigureAwait(true);

        using HttpResponseMessage regenerated = await session.PostAsync("/api/account/recovery-key", new { grantId }).ConfigureAwait(true);
        using HttpResponseMessage replay = await session.PostAsync("/api/account/recovery-key", new { grantId }).ConfigureAwait(true);

        using JsonDocument body = JsonDocument.Parse(await regenerated.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        string newKey = body.RootElement.GetProperty("recoveryKey").GetString()!;
        string replayBody = await replay.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        (string email, string name) = await IdentityOfAsync(fixture, account.AccountId).ConfigureAwait(true);
        List<string> sensitive = [oldKey.Value, oldKey.Value.Replace("-", string.Empty, StringComparison.Ordinal), newKey, newKey.Replace("-", string.Empty, StringComparison.Ordinal), session.CookieValue(SignInFlow.SessionCookie)!, session.CookieValue(ApiSession.AntiforgeryCookie)!];
        List<string> personal = [email, name];

        Assert.Equal(HttpStatusCode.Created, regenerated.StatusCode);
        Assert.Equal("no-store", regenerated.Headers.CacheControl?.ToString());
        Assert.Equal("no-store", replay.Headers.CacheControl?.ToString());
        AssertNoneIn([.. fixture.Logs.Messages], [.. sensitive, .. personal]);
        AssertNoneIn(await AuditTextAsync(fixture).ConfigureAwait(true), [.. sensitive, .. personal]);
        AssertNoneIn(traces.Values, [.. sensitive, .. personal]);
        AssertNoneIn([replayBody], [.. sensitive, .. personal]);
    }

    private static async Task RegisterPasskeyAsync(ApiSession session, SoftwareAuthenticator authenticator, List<Capture> captures, List<string> sensitive)
    {
        string options = await RecoveryFlow.PasskeyOptionsJsonAsync(session).ConfigureAwait(true);
        using JsonDocument optionsDocument = JsonDocument.Parse(options);
        string credential = authenticator.Create(options);
        captures.Add(await CaptureAsync(await RecoveryFlow.RegisterPasskeyAsync(session, "{}").ConfigureAwait(true)).ConfigureAwait(true));
        captures.Add(await CaptureAsync(await RecoveryFlow.RegisterPasskeyAsync(session, credential).ConfigureAwait(true)).ConfigureAwait(true));
        sensitive.AddRange([credential, optionsDocument.RootElement.GetProperty("challenge").GetString()!]);
    }

    private static async Task FinishWithTotpAndCompletionAsync(ApiSession session, List<Capture> captures, List<string> sensitive)
    {
        using HttpResponseMessage totp = await RecoveryFlow.StartTotpAsync(session).ConfigureAwait(true);
        using JsonDocument totpDocument = JsonDocument.Parse(await totp.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        string qrCode = totpDocument.RootElement.GetProperty("qrCode").GetString()!;
        string manualKey = totpDocument.RootElement.GetProperty("manualKey").GetString()!;
        string pendingKey = manualKey.Replace(" ", string.Empty, StringComparison.Ordinal);
        string confirmCode = TotpSeed.CurrentCode(pendingKey);
        sensitive.AddRange([qrCode, qrCode["data:image/svg+xml;base64,".Length..], manualKey, pendingKey, confirmCode]);
        captures.Add(new Capture((int)totp.StatusCode, totp.Headers.CacheControl?.ToString(), string.Empty));
        captures.Add(await CaptureAsync(await RecoveryFlow.ConfirmTotpAsync(session, TotpSeed.WrongCode(pendingKey)).ConfigureAwait(true)).ConfigureAwait(true));
        captures.Add(await CaptureAsync(await RecoveryFlow.ConfirmTotpAsync(session, confirmCode).ConfigureAwait(true)).ConfigureAwait(true));

        using HttpResponseMessage state = await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);
        captures.Add(await CaptureAsync(state).ConfigureAwait(true));
        using HttpResponseMessage completed = await RecoveryFlow.CompleteAsync(session).ConfigureAwait(true);
        using JsonDocument completion = JsonDocument.Parse(await completed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        string newKey = completion.RootElement.GetProperty("recoveryKey").GetString()!;
        captures.Add(new Capture((int)completed.StatusCode, completed.Headers.CacheControl?.ToString(), string.Empty));
        captures.Add(await CaptureAsync(await RecoveryFlow.CompleteAsync(session).ConfigureAwait(true)).ConfigureAwait(true));
        sensitive.AddRange([newKey, newKey.Replace("-", string.Empty, StringComparison.Ordinal), session.CookieValue(SignInFlow.SessionCookie)!, session.CookieValue(ApiSession.AntiforgeryCookie)!]);
    }

    private static async Task<Capture> CaptureAsync(HttpResponseMessage response)
    {
        using (response)
        {
            return new Capture((int)response.StatusCode, response.Headers.CacheControl?.ToString(), await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));
        }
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

    private sealed record Capture(int Status, string? CacheControl, string Body);

    private sealed class TraceCapture : IDisposable
    {
        private readonly ActivityListener _listener;

        private readonly List<string> _values = [];

        public TraceCapture()
        {
            _listener = new ActivityListener
            {
                ShouldListenTo = _ => true,
                Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = activity =>
                {
                    lock (_values)
                    {
                        _values.AddRange(activity.TagObjects.Select(tag => tag.Value?.ToString() ?? string.Empty));
                        _values.Add(activity.DisplayName);
                    }
                },
            };

            ActivitySource.AddActivityListener(_listener);
        }

        public IReadOnlyList<string> Values
        {
            get
            {
                lock (_values)
                {
                    return [.. _values];
                }
            }
        }

        public void Dispose()
        {
            _listener.Dispose();
        }
    }
}