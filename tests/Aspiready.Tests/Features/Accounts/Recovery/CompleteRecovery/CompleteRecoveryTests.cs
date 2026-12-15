using System.Buffers.Text;
using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.RecoveryKey;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.SignIn;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Recovery.CompleteRecovery;

[Trait("Category", "Integration")]
public sealed class CompleteRecoveryTests : IAsyncLifetime
{
    private const string Email = "active@example.test";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await RecoveryFlow.PrepareAsync(fixture).ConfigureAwait(false);
        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.SecurityNotificationEmailQueue).ConfigureAwait(false);
        await DropFailureTriggerAsync(fixture).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task CompletingReturnsTheLanguageAndAppearanceOfTheAccount()
    {
        Scenario scenario = await PrepareAsync(withTotp: false).ConfigureAwait(true);
        using IDisposable lease = scenario;
        await AccountPreferencesSeed.SetAsync(scenario.Fixture, scenario.AccountId, "pt-BR", AccountAppearance.Dark).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("pt-BR", body.RootElement.GetProperty("language").GetString());
        Assert.Equal("Dark", body.RootElement.GetProperty("appearance").GetString());
    }

    [Fact]
    public async Task ASingleLanguageInstallationReturnsTheConfiguredLanguage()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory single = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["Localization:Mode"] = "single", ["Localization:Language"] = "es" });
        await using (single.ConfigureAwait(true))
        {
            Scenario scenario = await PrepareAsync(withTotp: false, api: single).ConfigureAwait(true);
            using IDisposable lease = scenario;
            await AccountPreferencesSeed.SetAsync(fixture, scenario.AccountId, "pt-BR", AccountAppearance.Light).ConfigureAwait(true);

            using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal("es", body.RootElement.GetProperty("language").GetString());
            Assert.Equal("Light", body.RootElement.GetProperty("appearance").GetString());
        }
    }

    [Fact]
    public async Task CompletingAppliesEveryEffectInOneTransaction()
    {
        Scenario scenario = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using IDisposable lease = scenario;
        Guid otherDevice = (await SessionSeed.StartAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(true)).SessionId;
        await SeedChallengeAndGrantAsync(scenario).ConfigureAwait(true);
        using ApiSession second = await RecoveryFlow.StartedAsync(scenario.Api, Email).ConfigureAwait(true);
        Account before = await LoadAccountAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(true);
        string storedTotpBefore = (await TotpFlow.RawKeyAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(true))!;
        string cookieBefore = scenario.Session.CookieValue(RecoveryFlow.Cookie)!;

        using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        string newKey = body.RootElement.GetProperty("recoveryKey").GetString()!;
        Account after = await LoadAccountAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(TokenHash(newKey), after.RecoveryKeyHash);
        Assert.NotEqual(before.RecoveryKeyHash, after.RecoveryKeyHash, StringComparer.Ordinal);
        Assert.Equal(scenario.Fixture.Time.GetStorableUtcNow(), after.RecoveryKeyCreatedAt);
        Assert.Null(after.RecoveryKeyAcknowledgedAt);
        Assert.NotEqual(before.SecurityStamp, after.SecurityStamp, StringComparer.Ordinal);
        Assert.True(after.TwoFactorEnabled);
        Assert.Equal([scenario.NewAuthenticator.CredentialId], await CredentialIdsAsync(scenario.Fixture).ConfigureAwait(true));
        Assert.NotEqual(storedTotpBefore, await TotpFlow.RawKeyAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(true), StringComparer.Ordinal);
        Assert.Equal(scenario.PendingTotpKey, await TotpFlow.KeyAsync(scenario.Api.Services, scenario.AccountId).ConfigureAwait(true));
        Assert.Empty(await RecoveryFlow.RecoveriesAsync(scenario.Fixture).ConfigureAwait(true));
        Assert.Equal(0L, await CountAsync(scenario.Fixture, "SignInChallenges").ConfigureAwait(true));
        Assert.Equal(0L, await CountAsync(scenario.Fixture, "SensitiveOperationGrants").ConfigureAwait(true));
        await AssertNewSessionOnlyAsync(scenario, otherDevice).ConfigureAwait(true);
        await AssertCookiesAsync(scenario, cookieBefore).ConfigureAwait(true);
        await AssertAuditAsync(scenario).ConfigureAwait(true);
    }

    [Fact]
    public async Task TheNotificationIsQueuedForTheAccount()
    {
        Scenario scenario = await PrepareAsync(withTotp: false).ConfigureAwait(true);
        using IDisposable lease = scenario;

        using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);

        int queued = 0;
        await Eventually.HoldsAsync(
            async () =>
            {
                queued += await scenario.Fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.SecurityNotificationEmailQueue).ConfigureAwait(false);

                return queued >= 1;
            },
            "the account recovered notification is queued").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, queued);
    }

    [Fact]
    public async Task TheOldPasskeyNoLongerSignsInAndTheNewOneDoes()
    {
        Scenario scenario = await PrepareAsync(withTotp: false).ConfigureAwait(true);
        using IDisposable lease = scenario;
        using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, await SignInStatusAsync(scenario.Api, scenario.AccountId, scenario.OldAuthenticator).ConfigureAwait(true));
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(scenario.Api, scenario.AccountId, scenario.NewAuthenticator).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheNewPasskeyAndTheNewTotpSecretSignInAndTheOldSecretIsRejected()
    {
        Scenario scenario = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using IDisposable lease = scenario;
        using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);
        using ApiSession rejected = new(scenario.Api);
        string rejectedOptions = await SignInFlow.CreateOptionsAsync(rejected).ConfigureAwait(true);
        using HttpResponseMessage rejectedChallenge = await SignInFlow.SignInAsync(rejected, scenario.NewAuthenticator.Get(rejectedOptions, scenario.AccountId.ToString())).ConfigureAwait(true);
        using HttpResponseMessage oldCode = await SignInFlow.PostCodeAsync(rejected, TotpSeed.CurrentCode(scenario.OldTotpKey)).ConfigureAwait(true);
        using ApiSession accepted = new(scenario.Api);
        string acceptedOptions = await SignInFlow.CreateOptionsAsync(accepted).ConfigureAwait(true);
        using HttpResponseMessage acceptedChallenge = await SignInFlow.SignInAsync(accepted, scenario.NewAuthenticator.Get(acceptedOptions, scenario.AccountId.ToString(), signCount: 2)).ConfigureAwait(true);

        using HttpResponseMessage newCode = await SignInFlow.PostCodeAsync(accepted, NextStepCode(scenario.PendingTotpKey)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, rejectedChallenge.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(oldCode, HttpStatusCode.BadRequest, "totp.codeInvalid").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.OK, acceptedChallenge.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newCode.StatusCode);
    }

    [Fact]
    public async Task EveryEarlierSessionIsSignedOutAndTheBrowserSessionIsReplaced()
    {
        Scenario scenario = await PrepareAsync(withTotp: false).ConfigureAwait(true);
        using IDisposable lease = scenario;
        using ApiSession earlier = await SessionSeed.SignedInAsync(scenario.Api, await SessionSeed.StartAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(true)).ConfigureAwait(true);
        StartedDeviceSession carried = await SessionSeed.StartAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(true);
        scenario.Session.AddCookie(SignInFlow.SessionCookie, carried.Token);
        await scenario.Session.RefreshAntiforgeryAsync().ConfigureAwait(true);
        using HttpResponseMessage before = await earlier.GetAsync("/api/account/security").ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);

        using HttpResponseMessage afterEarlier = await earlier.GetAsync("/api/account/security").ConfigureAwait(true);
        using HttpResponseMessage afterCurrent = await scenario.Session.GetAsync("/api/account/security").ConfigureAwait(true);
        using ApiSession carriedAgain = await SessionSeed.SignedInAsync(scenario.Api, carried).ConfigureAwait(true);
        using HttpResponseMessage afterCarried = await carriedAgain.GetAsync("/api/account/security").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, afterEarlier.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, afterCarried.StatusCode);
        Assert.Equal(HttpStatusCode.OK, afterCurrent.StatusCode);
    }

    [Fact]
    public async Task TheOldRecoveryKeyFailsANewProofAndTheNewOneOpensASession()
    {
        Scenario scenario = await PrepareAsync(withTotp: false).ConfigureAwait(true);
        using IDisposable lease = scenario;
        using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using ApiSession next = await RecoveryFlow.StartedAsync(scenario.Api, Email).ConfigureAwait(true);
        await RecoveryFlow.IssueCodeAsync(scenario.Fixture, "042917").ConfigureAwait(true);

        using HttpResponseMessage old = await RecoveryFlow.ProofAsync(next, "042917", scenario.RecoveryKey).ConfigureAwait(true);
        using HttpResponseMessage current = await RecoveryFlow.ProofAsync(next, "042917", body.RootElement.GetProperty("recoveryKey").GetString()).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(old, HttpStatusCode.BadRequest, "recovery.proofInvalid").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
    }

    [Fact]
    public async Task WithoutAPendingPasskeyNothingChangesAndTheAnswerIsAConflict()
    {
        Scenario scenario = await PrepareAsync(withTotp: false, registerPasskey: false).ConfigureAwait(true);
        using IDisposable lease = scenario;
        Snapshot before = await SnapshotAsync(scenario).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "recovery.incomplete").ConfigureAwait(true);
        Assert.Equal(before, await SnapshotAsync(scenario).ConfigureAwait(true));
        Assert.Equal(1, before.Recoveries);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WithoutAConfirmedTotpSecretNothingChangesAndTheAnswerIsAConflict(bool started)
    {
        Scenario scenario = await PrepareAsync(withTotp: true, confirmTotp: false).ConfigureAwait(true);
        using IDisposable lease = scenario;

        if (started)
        {
            _ = await RecoveryFlow.StartTotpKeyAsync(scenario.Session).ConfigureAwait(true);
        }

        Snapshot before = await SnapshotAsync(scenario).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "recovery.incomplete").ConfigureAwait(true);
        Assert.Equal(before, await SnapshotAsync(scenario).ConfigureAwait(true));
    }

    [Fact]
    public async Task ABlockedAccountIsRefusedAndNothingChanges()
    {
        Scenario scenario = await PrepareAsync(withTotp: false).ConfigureAwait(true);
        using IDisposable lease = scenario;
        await Sql.ExecuteAsync(scenario.Fixture.PlatformConnectionString, $"UPDATE \"AspNetUsers\" SET \"Status\" = 'Blocked' WHERE \"Id\" = '{scenario.AccountId}'", TestContext.Current.CancellationToken).ConfigureAwait(true);
        Snapshot before = await SnapshotAsync(scenario).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        Assert.Equal(before, await SnapshotAsync(scenario).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheProofStageAndAMissingCookieAreRefused()
    {
        Scenario scenario = await PrepareAsync(withTotp: false).ConfigureAwait(true);
        using IDisposable lease = scenario;
        using ApiSession proofStage = await RecoveryFlow.StartedAsync(scenario.Api, Email).ConfigureAwait(true);
        using ApiSession anonymous = new(scenario.Api);

        using HttpResponseMessage proof = await RecoveryFlow.CompleteAsync(proofStage).ConfigureAwait(true);
        using HttpResponseMessage none = await RecoveryFlow.CompleteAsync(anonymous).ConfigureAwait(true);

        using JsonDocument proofProblem = await ProblemAssert.HoldsAsync(proof, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument noneProblem = await ProblemAssert.HoldsAsync(none, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        Assert.Equal(2, (await RecoveryFlow.RecoveriesAsync(scenario.Fixture).ConfigureAwait(true)).Count);
    }

    [Fact]
    public async Task ACompletedRecoveryCannotBeCompletedAgain()
    {
        Scenario scenario = await PrepareAsync(withTotp: false).ConfigureAwait(true);
        using IDisposable lease = scenario;
        using HttpResponseMessage first = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);
        Account afterFirst = await LoadAccountAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(true);

        using HttpResponseMessage second = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(second, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(afterFirst.RecoveryKeyHash, (await LoadAccountAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(true)).RecoveryKeyHash);
    }

    [Fact]
    public async Task ConcurrentCompletionsOfTwoRecoveriesOfOneAccountHaveOneWinner()
    {
        Scenario scenario = await PrepareAsync(withTotp: false).ConfigureAwait(true);
        using IDisposable lease = scenario;
        using ApiSession other = await RecoveryFlow.StartedAsync(scenario.Api, Email).ConfigureAwait(true);
        Guid otherId = (await RecoveryFlow.RecoveriesAsync(scenario.Fixture).ConfigureAwait(true)).Single(recovery => recovery.Stage == RecoveryStage.ProofPending).Id;
        await RecoveryFlow.IssueCodeAsync(scenario.Fixture, "042917", recoveryId: otherId).ConfigureAwait(true);
        using HttpResponseMessage proof = await RecoveryFlow.ProofAsync(other, "042917", scenario.RecoveryKey).ConfigureAwait(true);
        using SoftwareAuthenticator otherAuthenticator = new();
        await RegisterAsync(other, otherAuthenticator).ConfigureAwait(true);

        HttpStatusCode[] statuses = await Task.WhenAll(StatusAsync(scenario.Session), StatusAsync(other)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, proof.StatusCode);
        Assert.Equal(1, statuses.Count(status => status == HttpStatusCode.Created));
        Assert.Equal(1, statuses.Count(status => status == HttpStatusCode.BadRequest));
        _ = Assert.Single(await CredentialIdsAsync(scenario.Fixture).ConfigureAwait(true));
        Assert.Equal(1L, await CountAsync(scenario.Fixture, "DeviceSessions").ConfigureAwait(true));
        Assert.Equal(1L, await Sql.ScalarAsync<long>(scenario.Fixture.PlatformConnectionString, $"SELECT count(*) FROM \"AuditEntries\" WHERE \"Action\" = '{AuditActions.AccountRecovered}'", TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Empty(await RecoveryFlow.RecoveriesAsync(scenario.Fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task AFailureAfterEveryChangeRollsTheWholeCompletionBack()
    {
        Scenario scenario = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using IDisposable lease = scenario;
        _ = await SessionSeed.StartAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(true);
        await SeedChallengeAndGrantAsync(scenario).ConfigureAwait(true);
        Snapshot before = await SnapshotAsync(scenario).ConfigureAwait(true);
        string storedTotpBefore = (await TotpFlow.RawKeyAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(true))!;
        await CreateFailureTriggerAsync(scenario.Fixture).ConfigureAwait(true);

        try
        {
            using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(scenario.Session).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }
        finally
        {
            await DropFailureTriggerAsync(scenario.Fixture).ConfigureAwait(true);
        }

        Assert.Equal(before, await SnapshotAsync(scenario).ConfigureAwait(true));
        Assert.Equal(storedTotpBefore, await TotpFlow.RawKeyAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(true));
        Assert.Equal(0L, await Sql.ScalarAsync<long>(scenario.Fixture.PlatformConnectionString, $"SELECT count(*) FROM \"AuditEntries\" WHERE \"Action\" = '{AuditActions.AccountRecovered}'", TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    private static string TokenHash(string key)
    {
        return TokenHasher.Hash(RecoveryKeyGenerator.Normalize(key)!);
    }

    private static string NextStepCode(string key)
    {
        return TotpGenerator.Generate(key, DateTimeOffset.UtcNow.AddSeconds(TotpGenerator.StepSeconds));
    }

    private static async Task<HttpStatusCode> StatusAsync(ApiSession session)
    {
        using HttpResponseMessage response = await RecoveryFlow.CompleteAsync(session).ConfigureAwait(false);

        return response.StatusCode;
    }

    private static async Task RegisterAsync(ApiSession session, SoftwareAuthenticator authenticator)
    {
        string options = await RecoveryFlow.PasskeyOptionsJsonAsync(session).ConfigureAwait(false);
        using HttpResponseMessage response = await RecoveryFlow.RegisterPasskeyAsync(session, authenticator.Create(options)).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task<HttpStatusCode> SignInStatusAsync(ApiFactory api, Guid accountId, SoftwareAuthenticator authenticator)
    {
        using ApiSession session = new(api);
        string options = await SignInFlow.CreateOptionsAsync(session).ConfigureAwait(false);
        using HttpResponseMessage response = await SignInFlow.SignInAsync(session, authenticator.Get(options, accountId.ToString(), signCount: 3)).ConfigureAwait(false);

        return response.StatusCode;
    }

    private static async Task SeedChallengeAndGrantAsync(Scenario scenario)
    {
        DateTimeOffset now = scenario.Fixture.Time.GetStorableUtcNow();
        PlatformDbContext platform = PlatformData.Open(scenario.Fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.SignInChallenges.Add(new SignInChallenge { Id = Guid.CreateVersion7(now), AccountId = scenario.AccountId, CreatedAt = now, ExpiresAt = now + SignInChallenge.Lifetime });
            _ = platform.SensitiveOperationGrants.Add(new SensitiveOperationGrant
            {
                Id = Guid.CreateVersion7(now),
                AccountId = scenario.AccountId,
                Action = SensitiveOperations.TotpDisable,
                ResourceId = scenario.AccountId.ToString(),
                State = GrantState.Granted,
                CreatedAt = now,
                ExpiresAt = now + TimeSpan.FromMinutes(5),
            });
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task AssertNewSessionOnlyAsync(Scenario scenario, Guid otherDevice)
    {
        PlatformDbContext platform = PlatformData.Open(scenario.Fixture);
        await using (platform.ConfigureAwait(false))
        {
            DeviceSession current = await platform.DeviceSessions.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            Assert.Equal(scenario.AccountId, current.AccountId);
            Assert.NotEqual(otherDevice, current.Id);
            Assert.Equal(scenario.Fixture.Time.GetStorableUtcNow(), current.CreatedAt);
        }
    }

    private static async Task AssertCookiesAsync(Scenario scenario, string recoveryCookieBefore)
    {
        string sessionCookie = scenario.Session.LastSetCookies.Single(value => value.StartsWith(SignInFlow.SessionCookie + "=", StringComparison.Ordinal));

        Assert.Contains("httponly", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(scenario.Session.LastSetCookies, value => value.StartsWith(RecoveryFlow.Cookie + "=;", StringComparison.Ordinal));
        Assert.Contains(scenario.Session.LastSetCookies, value => value.StartsWith(ApiSession.AntiforgeryCookie + "=", StringComparison.Ordinal));
        Assert.NotNull(recoveryCookieBefore);

        using HttpResponseMessage probe = await scenario.Session.GetAsync("/api/account/security").ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, probe.StatusCode);
    }

    private static async Task AssertAuditAsync(Scenario scenario)
    {
        PlatformDbContext platform = PlatformData.Open(scenario.Fixture);
        await using (platform.ConfigureAwait(false))
        {
            AuditEntry recovered = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.AccountRecovered, TestContext.Current.CancellationToken).ConfigureAwait(false);
            DeviceSession session = await platform.DeviceSessions.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
            AuditEntry signedIn = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.SignedIn && entry.SubjectId == session.Id, TestContext.Current.CancellationToken).ConfigureAwait(false);

            Assert.Equal(scenario.AccountId, recovered.ActorAccountId);
            Assert.Equal(scenario.AccountId, recovered.SubjectId);
            Assert.False(string.IsNullOrEmpty(recovered.ClientAddressHash));
            Assert.Equal(scenario.Fixture.Time.GetStorableUtcNow(), recovered.OccurredAt);
            Assert.Equal(scenario.AccountId, signedIn.ActorAccountId);
        }
    }

    private static async Task<Account> LoadAccountAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.AsNoTracking().SingleAsync(candidate => candidate.Id == accountId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<IReadOnlyList<byte[]>> CredentialIdsAsync(IntegrationFixture fixture)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.UserPasskeys.AsNoTracking().Select(passkey => passkey.CredentialId).ToListAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<long> CountAsync(IntegrationFixture fixture, string table)
    {
        return await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, $"SELECT count(*) FROM \"{table}\"", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task<Snapshot> SnapshotAsync(Scenario scenario)
    {
        Account account = await LoadAccountAsync(scenario.Fixture, scenario.AccountId).ConfigureAwait(false);
        IReadOnlyList<byte[]> credentials = await CredentialIdsAsync(scenario.Fixture).ConfigureAwait(false);
        string credentialsText = string.Join(',', credentials.Select(credential => Base64Url.EncodeToString(credential)).Order(StringComparer.Ordinal));
        string stamps = await Sql.ScalarAsync<string>(scenario.Fixture.PlatformConnectionString, $"SELECT \"SecurityStamp\" || \"ConcurrencyStamp\" FROM \"AspNetUsers\" WHERE \"Id\" = '{scenario.AccountId}'", TestContext.Current.CancellationToken).ConfigureAwait(false);

        return new Snapshot(
            account.RecoveryKeyHash,
            account.RecoveryKeyAcknowledgedAt,
            stamps,
            credentialsText,
            await CountAsync(scenario.Fixture, "DeviceSessions").ConfigureAwait(false),
            await CountAsync(scenario.Fixture, "SignInChallenges").ConfigureAwait(false),
            await CountAsync(scenario.Fixture, "SensitiveOperationGrants").ConfigureAwait(false),
            (await RecoveryFlow.RecoveriesAsync(scenario.Fixture).ConfigureAwait(false)).Count,
            await CountAsync(scenario.Fixture, "AuditEntries").ConfigureAwait(false));
    }

    private static async Task CreateFailureTriggerAsync(IntegrationFixture fixture)
    {
        await Sql.ExecuteAsync(
            fixture.PlatformConnectionString,
            """
            CREATE FUNCTION fail_recovery_audit() RETURNS trigger AS $$
            BEGIN
                IF NEW."Action" = 'AccountRecovered' THEN
                    RAISE EXCEPTION 'forced failure';
                END IF;
                RETURN NEW;
            END
            $$ LANGUAGE plpgsql;
            CREATE TRIGGER fail_recovery_audit BEFORE INSERT ON "AuditEntries" FOR EACH ROW EXECUTE FUNCTION fail_recovery_audit();
            """,
            TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task DropFailureTriggerAsync(IntegrationFixture fixture)
    {
        await Sql.ExecuteAsync(
            fixture.PlatformConnectionString,
            "DROP TRIGGER IF EXISTS fail_recovery_audit ON \"AuditEntries\"; DROP FUNCTION IF EXISTS fail_recovery_audit();",
            TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task<Scenario> PrepareAsync(bool withTotp, bool registerPasskey = true, bool confirmTotp = true, ApiFactory? api = null)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        api ??= await fixture.GetApiAsync().ConfigureAwait(false);
        (Guid accountId, string recoveryKey) = await RecoveryFlow.CreateRecoverableAccountAsync(api, fixture, Email).ConfigureAwait(false);
        Scenario scenario = new(fixture, api, accountId, recoveryKey);

        try
        {
            await RecoveryFlow.AttachPasskeyAsync(api.Services, accountId, Email, scenario.OldAuthenticator).ConfigureAwait(false);
            scenario.OldTotpKey = withTotp ? await TotpSeed.EnableAsync(api.Services, accountId).ConfigureAwait(false) : string.Empty;
            scenario.Session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(false);

            if (registerPasskey)
            {
                await RegisterAsync(scenario.Session, scenario.NewAuthenticator).ConfigureAwait(false);
            }

            if (withTotp && confirmTotp)
            {
                scenario.PendingTotpKey = await RecoveryFlow.StartTotpKeyAsync(scenario.Session).ConfigureAwait(false);
                using HttpResponseMessage confirmed = await RecoveryFlow.ConfirmTotpAsync(scenario.Session, TotpSeed.CurrentCode(scenario.PendingTotpKey)).ConfigureAwait(false);

                Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
            }

            return scenario;
        }
        catch
        {
            scenario.Dispose();

            throw;
        }
    }

    private sealed record Snapshot(string? RecoveryKeyHash, DateTimeOffset? Acknowledged, string Stamps, string Credentials, long Sessions, long Challenges, long Grants, int Recoveries, long Audits);

    private sealed class Scenario(IntegrationFixture fixture, ApiFactory api, Guid accountId, string recoveryKey) : IDisposable
    {
        public IntegrationFixture Fixture { get; } = fixture;

        public ApiFactory Api { get; } = api;

        public Guid AccountId { get; } = accountId;

        public string RecoveryKey { get; } = recoveryKey;

        public SoftwareAuthenticator OldAuthenticator { get; } = new();

        public SoftwareAuthenticator NewAuthenticator { get; } = new();

        public string OldTotpKey { get; set; } = string.Empty;

        public string PendingTotpKey { get; set; } = string.Empty;

        public ApiSession Session { get; set; } = null!;

        public void Dispose()
        {
            Session?.Dispose();
            OldAuthenticator.Dispose();
            NewAuthenticator.Dispose();
        }
    }
}