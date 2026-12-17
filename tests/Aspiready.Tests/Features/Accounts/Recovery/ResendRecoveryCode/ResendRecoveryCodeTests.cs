using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Accounts.Recovery.ResendRecoveryCode;

[Trait("Category", "Integration")]
public sealed class ResendRecoveryCodeTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await RecoveryFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("active@example.test")]
    [InlineData("nobody@example.test")]
    public async Task ResendingBeforeSixtySecondsAnswersTooSoonWithTheSecondsToWaitForEveryAddress(string email)
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, email).ConfigureAwait(true);
        AccountRecovery before = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();

        fixture.Time.Advance(TimeSpan.FromSeconds(30));
        using HttpResponseMessage response = await RecoveryFlow.ResendAsync(session).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.TooManyRequests, "recovery.resendTooSoon").ConfigureAwait(true);
        AccountRecovery after = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        Assert.Equal(TimeSpan.FromSeconds(30), response.Headers.RetryAfter?.Delta);
        Assert.Equal(before.CodeRequestedAt, after.CodeRequestedAt);
        Assert.Equal(before.ExpiresAt, after.ExpiresAt);
        await RecoveryFlow.AssertQueuedCodeEmailsAsync(fixture, 1).ConfigureAwait(true);
    }

    [Fact]
    public async Task ResendingAfterSixtySecondsRenewsTheRequestKeepsTheAttemptsReissuesTheCookieAndQueuesOneMessage()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        await RecoveryFlow.UpdateAsync(fixture, "\"FailedAttempts\" = 2").ConfigureAwait(true);
        string firstCookie = session.CookieValue(RecoveryFlow.Cookie)!;

        fixture.Time.Advance(TimeSpan.FromSeconds(60));
        using HttpResponseMessage response = await RecoveryFlow.ResendAsync(session).ConfigureAwait(true);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        AccountRecovery stored = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        DateTimeOffset now = fixture.Time.GetStorableUtcNow();
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(now + TimeSpan.FromSeconds(60), body.RootElement.GetProperty("resendAvailableAt").GetDateTimeOffset());
        Assert.Equal(now + TimeSpan.FromMinutes(15), body.RootElement.GetProperty("expiresAt").GetDateTimeOffset());
        Assert.Equal(now, stored.CodeRequestedAt);
        Assert.Equal(now + TimeSpan.FromMinutes(15), stored.ExpiresAt);
        Assert.Equal(2, stored.FailedAttempts);
        Assert.Contains(session.LastSetCookies, value => value.StartsWith(RecoveryFlow.Cookie + "=", StringComparison.Ordinal) && !value.StartsWith(RecoveryFlow.Cookie + "=;", StringComparison.Ordinal));
        Assert.NotEqual(firstCookie, session.CookieValue(RecoveryFlow.Cookie), StringComparer.Ordinal);
        await RecoveryFlow.AssertQueuedCodeEmailsAsync(fixture, 2).ConfigureAwait(true);
    }

    [Fact]
    public async Task AKnownAndAnUnknownAddressGetTheSameResendAnswer()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession known = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        using ApiSession unknown = await RecoveryFlow.StartedAsync(api, "nobody@example.test").ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromSeconds(60));
        using HttpResponseMessage first = await RecoveryFlow.ResendAsync(known).ConfigureAwait(true);
        using HttpResponseMessage second = await RecoveryFlow.ResendAsync(unknown).ConfigureAwait(true);

        Assert.Equal(first.StatusCode, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true), await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        await RecoveryFlow.AssertQueuedCodeEmailsAsync(fixture, 4).ConfigureAwait(true);
    }

    [Fact]
    public async Task TheFourthCodeForOneAddressInTheHourIsNotQueuedButTheAnswerIsTheSame()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        List<HttpStatusCode> statuses = [];

        for (int resend = 0; resend < 3; resend++)
        {
            fixture.Time.Advance(TimeSpan.FromSeconds(60));
            using HttpResponseMessage response = await RecoveryFlow.ResendAsync(session).ConfigureAwait(true);

            statuses.Add(response.StatusCode);
        }

        Assert.Equal([HttpStatusCode.Accepted, HttpStatusCode.Accepted, HttpStatusCode.Accepted], statuses);
        await RecoveryFlow.AssertQueuedCodeEmailsAsync(fixture, 3).ConfigureAwait(true);
    }

    [Fact]
    public async Task ParallelResendsAcceptExactlyOneAndQueueOneMessage()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromSeconds(60));

        HttpStatusCode[] statuses = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            using HttpResponseMessage response = await session.PostAsync(RecoveryFlow.CodePath, body: null).ConfigureAwait(false);

            return response.StatusCode;
        })).ConfigureAwait(true);

        Assert.Equal(1, statuses.Count(status => status == HttpStatusCode.Accepted));
        Assert.Equal(4, statuses.Count(status => status == HttpStatusCode.TooManyRequests));
        await RecoveryFlow.AssertQueuedCodeEmailsAsync(fixture, 2).ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromSeconds(60));
        using HttpResponseMessage followUp = await RecoveryFlow.ResendAsync(session).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Accepted, followUp.StatusCode);
        await RecoveryFlow.AssertQueuedCodeEmailsAsync(fixture, 1).ConfigureAwait(true);
    }

    [Fact]
    public async Task WithoutAValidRecoveryResendAnswersRecoveryInvalid()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);
        using ApiSession exhausted = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        await RecoveryFlow.UpdateAsync(fixture, "\"FailedAttempts\" = 5").ConfigureAwait(true);
        using ApiSession expired = await RecoveryFlow.StartedAsync(api, "active@example.test", clientAddress: "203.0.113.50").ConfigureAwait(true);

        using HttpResponseMessage withoutCookie = await RecoveryFlow.ResendAsync(anonymous).ConfigureAwait(true);
        using HttpResponseMessage whenExhausted = await RecoveryFlow.ResendAsync(exhausted).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(15));
        using HttpResponseMessage whenExpired = await RecoveryFlow.ResendAsync(expired).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(withoutCookie, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(whenExhausted, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(whenExpired, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task ASessionStageRecoveryCannotBeResentAndItsCookieEnds()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        await RecoveryFlow.UpdateAsync(fixture, "\"Stage\" = 'SessionOpen'").ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromSeconds(60));
        using HttpResponseMessage response = await RecoveryFlow.ResendAsync(session).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        Assert.Contains(session.LastSetCookies, value => value.StartsWith(RecoveryFlow.Cookie + "=;", StringComparison.Ordinal));
        Assert.Equal(RecoveryStage.SessionOpen, (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().Stage);
    }

    [Fact]
    public async Task ResendingWithoutAnAntiforgeryTokenIsRejectedAndNothingChanges()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        AccountRecovery before = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        fixture.Time.Advance(TimeSpan.FromSeconds(60));

        using HttpResponseMessage response = await session.PostAsync(RecoveryFlow.CodePath, body: null, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Equal(before.CodeRequestedAt, (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().CodeRequestedAt);
    }

    [Fact]
    public async Task TheWorkerMintsANewCodeAfterAResendAndTheNewHashReplacesTheOldOne()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the first code is delivered").ConfigureAwait(true);
        await Eventually.HoldsAsync(async () => (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(false)).Single().CodeHash is not null, "the first hash is stored").ConfigureAwait(true);
        string firstHash = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().CodeHash!;

        fixture.Time.Advance(TimeSpan.FromSeconds(60));
        using HttpResponseMessage response = await RecoveryFlow.ResendAsync(session).ConfigureAwait(true);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 2, "the second code is delivered").ConfigureAwait(true);
        await Eventually.HoldsAsync(async () => !string.Equals((await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(false)).Single().CodeHash, firstHash, StringComparison.Ordinal), "the new hash replaces the old one").ConfigureAwait(true);

        AccountRecovery stored = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        string secondCode = CodeIn(fixture.Emails.Delivered[1].TextBody);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(RecoveryCode.Hash(stored.Id, secondCode), stored.CodeHash);
        Assert.NotEqual(RecoveryCode.Hash(stored.Id, CodeIn(fixture.Emails.Delivered[0].TextBody)), stored.CodeHash, StringComparer.Ordinal);
    }

    [Fact]
    public async Task TheCodeIsIssuedWhenTheClockHasSubMicrosecondPrecision()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(true);
        TimeSpan extra = TimeSpan.FromTicks(5);
        fixture.Time.Advance(extra);

        try
        {
            using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);

            await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the code is delivered").ConfigureAwait(true);
            await Eventually.HoldsAsync(async () => (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(false)).Single().CodeIssuedAt is not null, "the code is issued").ConfigureAwait(true);
        }
        finally
        {
            fixture.Time.Advance(TimeSpan.FromTicks(TimeSpan.TicksPerMicrosecond) - extra);
        }
    }

    [Fact]
    public async Task AnAcceptedResendRefusesThePreviousCodeEvenWhenNoNewEmailIsSent()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        (_, string key) = await RecoveryFlow.CreateRecoverableAccountAsync(api, fixture, "active@example.test").ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);

        for (int resend = 0; resend < 2; resend++)
        {
            fixture.Time.Advance(TimeSpan.FromSeconds(60));
            using HttpResponseMessage accepted = await RecoveryFlow.ResendAsync(session).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        }

        await RecoveryFlow.IssueCodeAsync(fixture, "042917").ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromSeconds(60));
        using HttpResponseMessage withheld = await RecoveryFlow.ResendAsync(session).ConfigureAwait(true);
        using HttpResponseMessage proof = await RecoveryFlow.ProofAsync(session, "042917", key).ConfigureAwait(true);

        AccountRecovery stored = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        Assert.Equal(HttpStatusCode.Accepted, withheld.StatusCode);
        Assert.Null(stored.CodeHash);
        Assert.Null(stored.CodeIssuedAt);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(proof, HttpStatusCode.BadRequest, "recovery.proofInvalid").ConfigureAwait(true);
        await RecoveryFlow.AssertQueuedCodeEmailsAsync(fixture, 3).ConfigureAwait(true);
    }

    private static string CodeIn(string text)
    {
        return Assert.Single(text.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries), word => word.Length == RecoveryCode.Length && word.All(char.IsAsciiDigit));
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        _ = await RecoveryFlow.CreateAccountAsync(api, fixture, "active@example.test").ConfigureAwait(false);

        return (fixture, api);
    }
}