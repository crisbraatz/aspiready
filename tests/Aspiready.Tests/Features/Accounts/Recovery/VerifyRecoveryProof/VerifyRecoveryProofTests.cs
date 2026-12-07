using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Recovery.VerifyRecoveryProof;

[Trait("Category", "Integration")]
public sealed class VerifyRecoveryProofTests : IAsyncLifetime
{
    private const string Email = "active@example.test";

    private const string Code = "042917";

    public async ValueTask InitializeAsync()
    {
        await RecoveryFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ACorrectCodeAndKeyInAnyCaseWithSpacesAndHyphensOpensTheSessionStage()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);
        await RecoveryFlow.IssueCodeAsync(fixture, Code).ConfigureAwait(true);
        AccountRecovery before = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        string cookieBefore = session.CookieValue(RecoveryFlow.Cookie)!;

        using HttpResponseMessage response = await RecoveryFlow.ProofAsync(session, " 042 917 ", Lowercase(key).Replace("-", " ", StringComparison.Ordinal)).ConfigureAwait(true);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        AccountRecovery after = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.False(body.RootElement.GetProperty("totpRequired").GetBoolean());
        Assert.Equal(fixture.Time.GetStorableUtcNow() + TimeSpan.FromMinutes(15), body.RootElement.GetProperty("expiresAt").GetDateTimeOffset());
        Assert.Equal(RecoveryStage.SessionOpen, after.Stage);
        Assert.NotEqual(before.StateVersion, after.StateVersion);
        Assert.Null(after.CodeHash);
        Assert.Null(after.CodeIssuedAt);
        Assert.False(after.TotpRequired);
        Assert.Equal(fixture.Time.GetStorableUtcNow() + TimeSpan.FromMinutes(15), after.ExpiresAt);
        Assert.NotEqual(cookieBefore, session.CookieValue(RecoveryFlow.Cookie), StringComparer.Ordinal);
        Assert.Contains(session.LastSetCookies, value => value.StartsWith(ApiSession.AntiforgeryCookie + "=", StringComparison.Ordinal));
        using HttpResponseMessage state = await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);
        using JsonDocument stateBody = JsonDocument.Parse(await state.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal("session", stateBody.RootElement.GetProperty("stage").GetString());
        await AssertAuditAsync(fixture, accountId).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAccountWithTotpOpensASessionThatRequiresIt()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        (_, string key) = await RecoveryFlow.CreateRecoverableAccountAsync(api, fixture, Email, twoFactorEnabled: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);
        await RecoveryFlow.IssueCodeAsync(fixture, Code).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.ProofAsync(session, Code, key).ConfigureAwait(true);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.True(body.RootElement.GetProperty("totpRequired").GetBoolean());
        Assert.True((await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().TotpRequired);
    }

    [Fact]
    public async Task TheCodeAloneOrTheKeyAloneNeverOpensASession()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);
        await RecoveryFlow.IssueCodeAsync(fixture, Code).ConfigureAwait(true);
        string wrongKey = OtherKey(key);

        using HttpResponseMessage codeOnly = await RecoveryFlow.ProofAsync(session, Code, wrongKey).ConfigureAwait(true);
        using HttpResponseMessage keyOnly = await RecoveryFlow.ProofAsync(session, "111111", key).ConfigureAwait(true);
        using HttpResponseMessage neither = await RecoveryFlow.ProofAsync(session, "222222", wrongKey).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(codeOnly, HttpStatusCode.BadRequest, "recovery.proofInvalid").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(keyOnly, HttpStatusCode.BadRequest, "recovery.proofInvalid").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(neither, HttpStatusCode.BadRequest, "recovery.proofInvalid").ConfigureAwait(true);
        Assert.Equal([4, 3, 2], [first.RootElement.GetProperty("attemptsRemaining").GetInt32(), second.RootElement.GetProperty("attemptsRemaining").GetInt32(), third.RootElement.GetProperty("attemptsRemaining").GetInt32()]);
        Assert.Equal(RecoveryStage.ProofPending, (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().Stage);
    }

    [Fact]
    public async Task AnExpiredCodeAnUnissuedCodeAndAReplacedCodeAllFailTheSameWay()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);

        using HttpResponseMessage unissued = await RecoveryFlow.ProofAsync(session, Code, key).ConfigureAwait(true);
        await RecoveryFlow.IssueCodeAsync(fixture, Code, age: TimeSpan.FromMinutes(15)).ConfigureAwait(true);
        using HttpResponseMessage expired = await RecoveryFlow.ProofAsync(session, Code, key).ConfigureAwait(true);
        await RecoveryFlow.IssueCodeAsync(fixture, "333333").ConfigureAwait(true);
        using HttpResponseMessage replaced = await RecoveryFlow.ProofAsync(session, Code, key).ConfigureAwait(true);
        using HttpResponseMessage replacement = await RecoveryFlow.ProofAsync(session, "333333", key).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(unissued, HttpStatusCode.BadRequest, "recovery.proofInvalid").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(expired, HttpStatusCode.BadRequest, "recovery.proofInvalid").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(replaced, HttpStatusCode.BadRequest, "recovery.proofInvalid").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.OK, replacement.StatusCode);
    }

    [Fact]
    public async Task UnknownBlockedAndUnconfirmedAccountsFailLikeAWrongProofEvenWithTheRightValues()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        (_, string blockedKey) = await RecoveryFlow.CreateRecoverableAccountAsync(api, fixture, "blocked@example.test", AccountStatus.Blocked).ConfigureAwait(true);
        (_, string unconfirmedKey) = await RecoveryFlow.CreateRecoverableAccountAsync(api, fixture, "unconfirmed@example.test", emailConfirmed: false).ConfigureAwait(true);
        (_, string activeKey) = await RecoveryFlow.CreateRecoverableAccountAsync(api, fixture, Email).ConfigureAwait(true);
        List<string> bodies = [];

        foreach ((string email, string key) in new[] { ("blocked@example.test", blockedKey), ("unconfirmed@example.test", unconfirmedKey), ("nobody@example.test", activeKey) })
        {
            bodies.Add(await WrongProofBodyAsync(api, fixture, email, key).ConfigureAwait(true));
        }

        Assert.All(await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true), recovery => Assert.Equal(RecoveryStage.ProofPending, recovery.Stage));
        _ = Assert.Single(bodies.Distinct(StringComparer.Ordinal));
    }

    [Fact]
    public async Task TheFifthFailureDeletesTheRecoveryAndTheCookie()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);
        await RecoveryFlow.IssueCodeAsync(fixture, Code).ConfigureAwait(true);
        List<int> remaining = [];

        for (int attempt = 0; attempt < 4; attempt++)
        {
            using HttpResponseMessage failure = await RecoveryFlow.ProofAsync(session, "111111", key).ConfigureAwait(true);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(failure, HttpStatusCode.BadRequest, "recovery.proofInvalid").ConfigureAwait(true);

            remaining.Add(problem.RootElement.GetProperty("attemptsRemaining").GetInt32());
        }

        using HttpResponseMessage fifth = await RecoveryFlow.ProofAsync(session, "111111", key).ConfigureAwait(true);
        string[] cleared = [.. session.LastSetCookies];
        using HttpResponseMessage afterwards = await RecoveryFlow.ProofAsync(session, Code, key).ConfigureAwait(true);

        using JsonDocument exhausted = await ProblemAssert.HoldsAsync(fifth, HttpStatusCode.BadRequest, "recovery.attemptsExhausted").ConfigureAwait(true);
        using JsonDocument gone = await ProblemAssert.HoldsAsync(afterwards, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        Assert.Equal([4, 3, 2, 1], remaining);
        Assert.Contains(cleared, value => value.StartsWith(RecoveryFlow.Cookie + "=;", StringComparison.Ordinal));
        Assert.Empty(await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task TenParallelWrongSubmissionsReserveAtMostFiveAttempts()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);
        await RecoveryFlow.IssueCodeAsync(fixture, Code).ConfigureAwait(true);

        string[] codes = await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
        {
            using HttpResponseMessage response = await session.PostAsync(RecoveryFlow.ProofPath, new { code = "111111", recoveryKey = key }).ConfigureAwait(false);
            using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));

            return problem.RootElement.GetProperty("code").GetString()!;
        })).ConfigureAwait(true);

        Assert.Equal(4, codes.Count(code => string.Equals(code, "recovery.proofInvalid", StringComparison.Ordinal)));
        Assert.Equal(1, codes.Count(code => string.Equals(code, "recovery.attemptsExhausted", StringComparison.Ordinal)));
        Assert.Equal(5, codes.Count(code => string.Equals(code, "recovery.invalid", StringComparison.Ordinal)));
        Assert.Empty(await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task ParallelCorrectSubmissionsOpenTheSessionExactlyOnce()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);
        await RecoveryFlow.IssueCodeAsync(fixture, Code).ConfigureAwait(true);

        HttpStatusCode[] statuses = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            using HttpResponseMessage response = await session.PostAsync(RecoveryFlow.ProofPath, new { code = Code, recoveryKey = key }).ConfigureAwait(false);

            return response.StatusCode;
        })).ConfigureAwait(true);

        Assert.Equal(1, statuses.Count(status => status == HttpStatusCode.OK));
        Assert.Equal(3, statuses.Count(status => status == HttpStatusCode.BadRequest));
        Assert.Equal(1, await CountAuditAsync(fixture, AuditActions.RecoveryProofAccepted).ConfigureAwait(true));
    }

    [Fact]
    public async Task AUsedCodeCannotBeReplayedWithTheOldOrTheNewCookie()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);
        string oldCookie = session.CookieValue(RecoveryFlow.Cookie)!;
        await RecoveryFlow.IssueCodeAsync(fixture, Code).ConfigureAwait(true);
        using HttpResponseMessage first = await RecoveryFlow.ProofAsync(session, Code, key).ConfigureAwait(true);
        using ApiSession replay = new(api);
        replay.AddCookie(RecoveryFlow.Cookie, oldCookie);

        using HttpResponseMessage withNewCookie = await RecoveryFlow.ProofAsync(session, Code, key).ConfigureAwait(true);
        using HttpResponseMessage withOldCookie = await RecoveryFlow.ProofAsync(replay, Code, key).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using JsonDocument second = await ProblemAssert.HoldsAsync(withNewCookie, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(withOldCookie, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task MalformedValuesAreRejectedWithFieldErrorsAndDoNotSpendAnAttempt()
    {
        (IntegrationFixture fixture, ApiFactory api, _, _) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);

        using HttpResponseMessage both = await RecoveryFlow.ProofAsync(session, "12345", "not-a-key").ConfigureAwait(true);
        using HttpResponseMessage nothing = await RecoveryFlow.ProofAsync(session, code: null, recoveryKey: null).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(both, HttpStatusCode.BadRequest, "recovery.code.format").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(nothing, HttpStatusCode.BadRequest, "recovery.code.format").ConfigureAwait(true);
        Assert.Equal(["recovery.code.format"], first.RootElement.GetProperty("errors").GetProperty("code").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Equal(["recovery.key.format"], first.RootElement.GetProperty("errors").GetProperty("recoveryKey").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Equal(0, (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().FailedAttempts);
    }

    [Fact]
    public async Task WithoutAValidCookieOrAnAntiforgeryTokenTheProofIsRefusedAndNothingIsSpent()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);
        using ApiSession tampered = new(api);
        tampered.AddCookie(RecoveryFlow.Cookie, "tampered");

        using HttpResponseMessage withoutCookie = await RecoveryFlow.ProofAsync(anonymous, Code, key).ConfigureAwait(true);
        using HttpResponseMessage withTampered = await RecoveryFlow.ProofAsync(tampered, Code, key).ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await session.PostAsync(RecoveryFlow.ProofPath, new { code = Code, recoveryKey = key }, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(withoutCookie, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(withTampered, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Equal(0, (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().FailedAttempts);
    }

    [Fact]
    public async Task AnExpiredRecoveryAnswersRecoveryInvalid()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);
        await RecoveryFlow.IssueCodeAsync(fixture, Code).ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromMinutes(15));
        using HttpResponseMessage response = await RecoveryFlow.ProofAsync(session, Code, key).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task NeitherTheCodeNorTheKeyAppearsInTheLogs()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);
        await RecoveryFlow.IssueCodeAsync(fixture, Code).ConfigureAwait(true);

        using HttpResponseMessage wrong = await RecoveryFlow.ProofAsync(session, "111111", key).ConfigureAwait(true);
        using HttpResponseMessage right = await RecoveryFlow.ProofAsync(session, Code, key).ConfigureAwait(true);

        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Code, StringComparison.Ordinal) || message.Contains("111111", StringComparison.Ordinal) || message.Contains(key, StringComparison.OrdinalIgnoreCase) || message.Contains(Email, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task TheWholeFlowWorksWithTheCodeThatTheWorkerSent()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the code is delivered").ConfigureAwait(true);
        await Eventually.HoldsAsync(async () => (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(false)).Single().CodeHash is not null, "the code hash is stored").ConfigureAwait(true);
        string code = Assert.Single(fixture.Emails.Delivered[0].TextBody.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries), word => word.Length == RecoveryCode.Length && word.All(char.IsAsciiDigit));

        using HttpResponseMessage response = await RecoveryFlow.ProofAsync(session, code, key).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(RecoveryStage.SessionOpen, (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().Stage);
    }

    private static async Task<string> WrongProofBodyAsync(ApiFactory api, IntegrationFixture fixture, string email, string key)
    {
        fixture.Time.Advance(TimeSpan.FromSeconds(1));
        using ApiSession session = await RecoveryFlow.StartedAsync(api, email).ConfigureAwait(false);
        IReadOnlyList<AccountRecovery> recoveries = await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(false);
        await RecoveryFlow.IssueCodeAsync(fixture, Code, recoveryId: recoveries[^1].Id).ConfigureAwait(false);

        using HttpResponseMessage response = await RecoveryFlow.ProofAsync(session, Code, key).ConfigureAwait(false);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.proofInvalid").ConfigureAwait(false);

        return await ProblemAssert.BodyWithoutTraceAsync(response).ConfigureAwait(false);
    }

    private static string Lowercase(string value)
    {
        return string.Concat(value.Select(character => char.IsAsciiLetterUpper(character) ? (char)(character | 0x20) : character));
    }

    private static string OtherKey(string key)
    {
        return key[0] == '0' ? "1" + key[1..] : "0" + key[1..];
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, Guid AccountId, string RecoveryKey)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        (Guid accountId, string key) = await RecoveryFlow.CreateRecoverableAccountAsync(api, fixture, Email).ConfigureAwait(false);

        return (fixture, api, accountId, key);
    }

    private static async Task AssertAuditAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            AuditEntry entry = await platform.AuditEntries.SingleAsync(candidate => candidate.Action == AuditActions.RecoveryProofAccepted, TestContext.Current.CancellationToken).ConfigureAwait(false);

            Assert.Equal(accountId, entry.ActorAccountId);
            Assert.Equal(accountId, entry.SubjectId);
            Assert.False(string.IsNullOrEmpty(entry.ClientAddressHash));
            Assert.Equal(fixture.Time.GetStorableUtcNow(), entry.OccurredAt);
        }
    }

    private static async Task<int> CountAuditAsync(IntegrationFixture fixture, string action)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.AuditEntries.CountAsync(entry => entry.Action == action, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}