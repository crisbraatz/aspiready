using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Accounts.Recovery.RecoveryTotp;

[Trait("Category", "Integration")]
public sealed class RecoveryTotpTests : IAsyncLifetime
{
    private const string Email = "active@example.test";

    public async ValueTask InitializeAsync()
    {
        await RecoveryFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task APendingCodeConfirmsWhileTheAccountKeepsItsStoredSecretAndTwoFactor()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string oldKey, string recoveryKey) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(true);
        string storedBefore = (await TotpFlow.RawKeyAsync(fixture, accountId).ConfigureAwait(true))!;
        string pendingKey = await RecoveryFlow.StartTotpKeyAsync(session).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.ConfirmTotpAsync(session, TotpSeed.CurrentCode(pendingKey)).ConfigureAwait(true);

        AccountRecovery row = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(fixture.Time.GetStorableUtcNow(), row.TotpConfirmedAt);
        Assert.NotNull(row.PendingTotpKey);
        Assert.NotEqual(oldKey, pendingKey, StringComparer.Ordinal);
        Assert.Equal(storedBefore, await TotpFlow.RawKeyAsync(fixture, accountId).ConfigureAwait(true));
        Assert.Equal(oldKey, await TotpFlow.KeyAsync(api.Services, accountId).ConfigureAwait(true));
        Assert.True(await TotpFlow.EnabledAsync(fixture, accountId).ConfigureAwait(true));
        using HttpResponseMessage state = await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);
        using JsonDocument stateBody = JsonDocument.Parse(await state.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.True(stateBody.RootElement.GetProperty("totpConfirmed").GetBoolean());
    }

    [Fact]
    public async Task TheStartResponseCarriesTheAuthenticatorContentAndIsNeverCached()
    {
        (IntegrationFixture fixture, ApiFactory api, _, _, string recoveryKey) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.StartTotpAsync(session).ConfigureAwait(true);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.StartsWith("data:image/svg+xml", body.RootElement.GetProperty("qrCode").GetString(), StringComparison.Ordinal);
        Assert.Equal(Email, body.RootElement.GetProperty("accountLabel").GetString());
        Assert.False(string.IsNullOrEmpty(body.RootElement.GetProperty("issuer").GetString()));
    }

    [Fact]
    public async Task TheCodeOfTheOldSecretIsRejectedAndSpendsAnAttempt()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string oldKey, string recoveryKey) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(true);
        _ = await RecoveryFlow.StartTotpKeyAsync(session).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.ConfirmTotpAsync(session, TotpSeed.CurrentCode(oldKey)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "totp.codeInvalid").ConfigureAwait(true);
        AccountRecovery row = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        Assert.Equal(4, problem.RootElement.GetProperty("attemptsRemaining").GetInt32());
        Assert.Equal(1, row.TotpFailedAttempts);
        Assert.Null(row.TotpConfirmedAt);
        Assert.NotNull(row.PendingTotpKey);
    }

    [Fact]
    public async Task TheFifthWrongCodeDiscardsThePendingKeyAndAStartResetsTheAttempts()
    {
        (IntegrationFixture fixture, ApiFactory api, _, _, string recoveryKey) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(true);
        string pendingKey = await RecoveryFlow.StartTotpKeyAsync(session).ConfigureAwait(true);
        string wrong = TotpSeed.WrongCode(pendingKey);
        List<int> remaining = [];

        for (int attempt = 0; attempt < AccountRecovery.MaxFailedAttempts; attempt++)
        {
            remaining.Add(await WrongCodeRemainingAsync(session, wrong).ConfigureAwait(true));
        }

        AccountRecovery exhausted = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        string replacement = await RecoveryFlow.StartTotpKeyAsync(session).ConfigureAwait(true);
        AccountRecovery restarted = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        using HttpResponseMessage confirmed = await RecoveryFlow.ConfirmTotpAsync(session, TotpSeed.CurrentCode(replacement)).ConfigureAwait(true);

        Assert.Equal([4, 3, 2, 1, 0], remaining);
        Assert.Null(exhausted.PendingTotpKey);
        Assert.Equal(0, restarted.TotpFailedAttempts);
        Assert.NotNull(restarted.PendingTotpKey);
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
    }

    [Fact]
    public async Task ConfirmingAfterTheFifthWrongCodeIsRefusedAndEndsTheRecoveryCookie()
    {
        (IntegrationFixture fixture, ApiFactory api, _, _, string recoveryKey) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(true);
        string pendingKey = await RecoveryFlow.StartTotpKeyAsync(session).ConfigureAwait(true);
        string wrong = TotpSeed.WrongCode(pendingKey);

        for (int attempt = 0; attempt < AccountRecovery.MaxFailedAttempts; attempt++)
        {
            _ = await WrongCodeRemainingAsync(session, wrong).ConfigureAwait(true);
        }

        using HttpResponseMessage afterwards = await RecoveryFlow.ConfirmTotpAsync(session, TotpSeed.CurrentCode(pendingKey)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(afterwards, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        Assert.Contains(session.LastSetCookies, value => value.StartsWith(RecoveryFlow.Cookie + "=;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task StartingAgainReplacesThePendingKeyAndClearsTheConfirmation()
    {
        (IntegrationFixture fixture, ApiFactory api, _, _, string recoveryKey) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(true);
        string first = await RecoveryFlow.StartTotpKeyAsync(session).ConfigureAwait(true);
        using HttpResponseMessage confirmed = await RecoveryFlow.ConfirmTotpAsync(session, TotpSeed.CurrentCode(first)).ConfigureAwait(true);
        AccountRecovery before = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();

        string second = await RecoveryFlow.StartTotpKeyAsync(session).ConfigureAwait(true);

        AccountRecovery after = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
        _ = Assert.NotNull(before.TotpConfirmedAt);
        Assert.NotEqual(first, second, StringComparer.Ordinal);
        Assert.NotEqual(before.PendingTotpKey, after.PendingTotpKey, StringComparer.Ordinal);
        Assert.Null(after.TotpConfirmedAt);
    }

    [Fact]
    public async Task ACodeThatWasAlreadyUsedIsRefused()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, _, string recoveryKey) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(true);
        string pendingKey = await RecoveryFlow.StartTotpKeyAsync(session).ConfigureAwait(true);
        string code = TotpSeed.CurrentCode(pendingKey);
        await Sql.ExecuteAsync(
            fixture.PlatformConnectionString,
            $"INSERT INTO \"TotpCodeUses\" (\"AccountId\", \"CodeHash\", \"UsedAt\", \"ExpiresAt\") VALUES ('{accountId}', '{TokenHasher.Hash(code)}', now(), now() + interval '1 hour')",
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.ConfirmTotpAsync(session, code).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "totp.codeInvalid").ConfigureAwait(true);
        Assert.Null((await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().TotpConfirmedAt);
    }

    [Fact]
    public async Task AMalformedCodeIsRejectedWithoutSpendingAnAttempt()
    {
        (IntegrationFixture fixture, ApiFactory api, _, _, string recoveryKey) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(true);
        _ = await RecoveryFlow.StartTotpKeyAsync(session).ConfigureAwait(true);

        foreach (string? code in new string?[] { null, string.Empty, "12345", "1234567", "12a456" })
        {
            await AssertMalformedAsync(session, code).ConfigureAwait(true);
        }

        Assert.Equal(0, (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().TotpFailedAttempts);
    }

    [Fact]
    public async Task ConfirmingBeforeStartingIsRefused()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string oldKey, string recoveryKey) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.ConfirmTotpAsync(session, TotpSeed.CurrentCode(oldKey)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        Assert.Equal(0, (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().TotpFailedAttempts);
    }

    [Fact]
    public async Task AnAccountWithoutTotpGetsAConflictOnBothRoutes()
    {
        (IntegrationFixture fixture, ApiFactory api, _, _, string recoveryKey) = await PrepareAsync(withTotp: false).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(true);

        using HttpResponseMessage start = await RecoveryFlow.StartTotpAsync(session).ConfigureAwait(true);
        using HttpResponseMessage confirm = await RecoveryFlow.ConfirmTotpAsync(session, "123456").ConfigureAwait(true);

        using JsonDocument startProblem = await ProblemAssert.HoldsAsync(start, HttpStatusCode.Conflict, "recovery.totpNotRequired").ConfigureAwait(true);
        using JsonDocument confirmProblem = await ProblemAssert.HoldsAsync(confirm, HttpStatusCode.Conflict, "recovery.totpNotRequired").ConfigureAwait(true);
        Assert.Null((await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().PendingTotpKey);
    }

    [Fact]
    public async Task ThePendingSecretIsNeverStoredInTheClear()
    {
        (IntegrationFixture fixture, ApiFactory api, _, _, string recoveryKey) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(true);

        string pendingKey = await RecoveryFlow.StartTotpKeyAsync(session).ConfigureAwait(true);

        string raw = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().PendingTotpKey!;
        long pendingTokens = await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, $"SELECT count(*) FROM \"AspNetUserTokens\" WHERE \"Value\" = '{pendingKey}'", TestContext.Current.CancellationToken).ConfigureAwait(true);
        Assert.DoesNotContain(pendingKey, raw, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, pendingTokens);
    }

    [Fact]
    public async Task TheProofStageCookieIsRefusedByBothRoutes()
    {
        (_, ApiFactory api, _, _, _) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);

        using HttpResponseMessage start = await RecoveryFlow.StartTotpAsync(session).ConfigureAwait(true);
        using HttpResponseMessage confirm = await RecoveryFlow.ConfirmTotpAsync(session, "123456").ConfigureAwait(true);

        using JsonDocument startProblem = await ProblemAssert.HoldsAsync(start, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument confirmProblem = await ProblemAssert.HoldsAsync(confirm, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task WithoutARecoveryCookieBothRoutesAreRefused()
    {
        (_, ApiFactory api, _, _, _) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage start = await RecoveryFlow.StartTotpAsync(session).ConfigureAwait(true);
        using HttpResponseMessage confirm = await RecoveryFlow.ConfirmTotpAsync(session, "123456").ConfigureAwait(true);

        using JsonDocument startProblem = await ProblemAssert.HoldsAsync(start, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument confirmProblem = await ProblemAssert.HoldsAsync(confirm, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task ABlockedAccountCannotStartANewSecret()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, _, string recoveryKey) = await PrepareAsync(withTotp: true).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, recoveryKey).ConfigureAwait(true);
        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"AspNetUsers\" SET \"Status\" = 'Blocked' WHERE \"Id\" = '{accountId}'", TestContext.Current.CancellationToken).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.StartTotpAsync(session).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        Assert.Null((await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().PendingTotpKey);
    }

    private static async Task<int> WrongCodeRemainingAsync(ApiSession session, string code)
    {
        using HttpResponseMessage response = await RecoveryFlow.ConfirmTotpAsync(session, code).ConfigureAwait(false);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "totp.codeInvalid").ConfigureAwait(false);

        return problem.RootElement.GetProperty("attemptsRemaining").GetInt32();
    }

    private static async Task AssertMalformedAsync(ApiSession session, string? code)
    {
        using HttpResponseMessage response = await RecoveryFlow.ConfirmTotpAsync(session, code).ConfigureAwait(false);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "totp.code.format").ConfigureAwait(false);

        Assert.Equal("totp.code.format", problem.RootElement.GetProperty("errors").GetProperty("code")[0].GetString());
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, Guid AccountId, string OldKey, string RecoveryKey)> PrepareAsync(bool withTotp)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        (Guid accountId, string recoveryKey) = await RecoveryFlow.CreateRecoverableAccountAsync(api, fixture, Email).ConfigureAwait(false);
        string oldKey = withTotp ? await TotpSeed.EnableAsync(api.Services, accountId).ConfigureAwait(false) : string.Empty;

        return (fixture, api, accountId, oldKey, recoveryKey);
    }
}