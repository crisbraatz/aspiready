using System.Buffers.Text;
using System.Net;
using System.Text;
using System.Text.Json;

using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Recovery.RegisterRecoveryPasskey;

[Trait("Category", "Integration")]
public sealed class RegisterRecoveryPasskeyTests : IAsyncLifetime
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
    public async Task CreationOptionsRequireUserVerificationOmitExcludedCredentialsAndStoreTheChallenge()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator existing = new();
        await RecoveryFlow.AttachPasskeyAsync(api.Services, accountId, Email, existing).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, key).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.PasskeyOptionsAsync(session).ConfigureAwait(true);

        using JsonDocument options = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        AccountRecovery row = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        JsonElement selection = options.RootElement.GetProperty("authenticatorSelection");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("required", selection.GetProperty("userVerification").GetString());
        Assert.Equal("required", selection.GetProperty("residentKey").GetString());
        Assert.False(options.RootElement.TryGetProperty("excludeCredentials", out _));
        Assert.Equal(accountId.ToString(), UserHandle(options.RootElement));
        Assert.NotNull(row.PasskeyChallengeHash);
        Assert.Null(row.PendingPasskey);
    }

    [Fact]
    public async Task RegisteringKeepsThePasskeyPendingWhileTheOldPasskeyStillSignsIn()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator existing = new();
        using SoftwareAuthenticator replacement = new();
        await RecoveryFlow.AttachPasskeyAsync(api.Services, accountId, Email, existing).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, key).ConfigureAwait(true);
        string options = await RecoveryFlow.PasskeyOptionsJsonAsync(session).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.RegisterPasskeyAsync(session, replacement.Create(options)).ConfigureAwait(true);

        AccountRecovery row = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Null(row.PasskeyChallengeHash);
        Assert.Equal(Base64Url.EncodeToString(replacement.CredentialId), PendingCredentialId(row));
        Assert.Equal([existing.CredentialId], await StoredCredentialIdsAsync(fixture).ConfigureAwait(true));
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(api, accountId, existing).ConfigureAwait(true));
        Assert.Equal(HttpStatusCode.BadRequest, await SignInStatusAsync(api, accountId, replacement).ConfigureAwait(true));
        using HttpResponseMessage state = await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);
        using JsonDocument stateBody = JsonDocument.Parse(await state.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.True(stateBody.RootElement.GetProperty("passkeyRegistered").GetBoolean());
    }

    [Fact]
    public async Task RegisteringAgainReplacesThePendingPasskey()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator first = new();
        using SoftwareAuthenticator second = new();
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, key).ConfigureAwait(true);
        await RegisterAsync(session, first).ConfigureAwait(true);

        await RegisterAsync(session, second).ConfigureAwait(true);

        AccountRecovery row = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        Assert.Equal(Base64Url.EncodeToString(second.CredentialId), PendingCredentialId(row));
    }

    [Fact]
    public async Task ReplayingTheSameCredentialIsRefusedAndKeepsTheFirstPasskey()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, key).ConfigureAwait(true);
        string credential = authenticator.Create(await RecoveryFlow.PasskeyOptionsJsonAsync(session).ConfigureAwait(true));
        using HttpResponseMessage first = await RecoveryFlow.RegisterPasskeyAsync(session, credential).ConfigureAwait(true);

        using HttpResponseMessage replay = await RecoveryFlow.RegisterPasskeyAsync(session, credential).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(replay, HttpStatusCode.BadRequest, "recovery.passkeyFailed").ConfigureAwait(true);
        AccountRecovery row = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single();
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(Base64Url.EncodeToString(authenticator.CredentialId), PendingCredentialId(row));
    }

    [Fact]
    public async Task AChallengeFromEarlierOptionsIsRefusedAfterNewOptionsAreIssued()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, key).ConfigureAwait(true);
        string stale = authenticator.Create(await RecoveryFlow.PasskeyOptionsJsonAsync(session).ConfigureAwait(true));
        _ = await RecoveryFlow.PasskeyOptionsJsonAsync(session).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.RegisterPasskeyAsync(session, stale).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.passkeyFailed").ConfigureAwait(true);
        Assert.Null((await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().PendingPasskey);
    }

    [Fact]
    public async Task APasskeyWithoutUserVerificationIsRefused()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new(userVerified: false);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, key).ConfigureAwait(true);
        string credential = authenticator.Create(await RecoveryFlow.PasskeyOptionsJsonAsync(session).ConfigureAwait(true));

        using HttpResponseMessage response = await RecoveryFlow.RegisterPasskeyAsync(session, credential).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.passkeyFailed").ConfigureAwait(true);
        Assert.Null((await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().PendingPasskey);
    }

    [Fact]
    public async Task APasskeyCreatedForAnotherUserHandleIsRefused()
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, key).ConfigureAwait(true);
        _ = await RecoveryFlow.PasskeyOptionsJsonAsync(session).ConfigureAwait(true);
        PasskeyCeremony foreign = new(api.Services);
        string foreignOptions = await foreign.RunAsync(signInManager => signInManager.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity
        {
            Id = Guid.NewGuid().ToString(),
            Name = "other@example.test",
            DisplayName = "Other Person",
        })).ConfigureAwait(true);
        session.AddCookie(SignInFlow.PasskeyStateCookie, foreign.Cookies[SignInFlow.PasskeyStateCookie]);

        using HttpResponseMessage response = await RecoveryFlow.RegisterPasskeyAsync(session, authenticator.Create(foreignOptions)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.passkeyFailed").ConfigureAwait(true);
        Assert.Null((await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().PendingPasskey);
    }

    [Fact]
    public async Task ACredentialThatIsAlreadyRegisteredIsRefused()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator existing = new();
        await RecoveryFlow.AttachPasskeyAsync(api.Services, accountId, Email, existing).ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, key).ConfigureAwait(true);
        string credential = existing.Create(await RecoveryFlow.PasskeyOptionsJsonAsync(session).ConfigureAwait(true));

        using HttpResponseMessage response = await RecoveryFlow.RegisterPasskeyAsync(session, credential).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.passkeyFailed").ConfigureAwait(true);
        Assert.Null((await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().PendingPasskey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    public async Task AnUnusableCredentialIsRefused(string? credential)
    {
        (IntegrationFixture fixture, ApiFactory api, _, string key) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, key).ConfigureAwait(true);
        _ = await RecoveryFlow.PasskeyOptionsJsonAsync(session).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.RegisterPasskeyAsync(session, credential).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.passkeyFailed").ConfigureAwait(true);
        Assert.Null((await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single().PendingPasskey);
    }

    [Fact]
    public async Task TheProofStageCookieIsRefusedByBothRoutes()
    {
        (_, ApiFactory api, _, _) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();
        using ApiSession session = await RecoveryFlow.StartedAsync(api, Email).ConfigureAwait(true);

        using HttpResponseMessage options = await RecoveryFlow.PasskeyOptionsAsync(session).ConfigureAwait(true);
        using HttpResponseMessage register = await RecoveryFlow.RegisterPasskeyAsync(session, "{}").ConfigureAwait(true);

        using JsonDocument optionsProblem = await ProblemAssert.HoldsAsync(options, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument registerProblem = await ProblemAssert.HoldsAsync(register, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task WithoutARecoveryCookieBothRoutesAreRefused()
    {
        (_, ApiFactory api, _, _) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage options = await RecoveryFlow.PasskeyOptionsAsync(session).ConfigureAwait(true);
        using HttpResponseMessage register = await RecoveryFlow.RegisterPasskeyAsync(session, "{}").ConfigureAwait(true);

        using JsonDocument optionsProblem = await ProblemAssert.HoldsAsync(options, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument registerProblem = await ProblemAssert.HoldsAsync(register, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task ABlockedAccountGetsNoOptions()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.OpenSessionAsync(api, fixture, Email, key).ConfigureAwait(true);
        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"AspNetUsers\" SET \"Status\" = 'Blocked' WHERE \"Id\" = '{accountId}'", TestContext.Current.CancellationToken).ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.PasskeyOptionsAsync(session).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
    }

    private static async Task RegisterAsync(ApiSession session, SoftwareAuthenticator authenticator)
    {
        string options = await RecoveryFlow.PasskeyOptionsJsonAsync(session).ConfigureAwait(false);
        using HttpResponseMessage response = await RecoveryFlow.RegisterPasskeyAsync(session, authenticator.Create(options)).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static string? UserHandle(JsonElement options)
    {
        string? encoded = options.GetProperty("user").GetProperty("id").GetString();

        return encoded is null ? null : Encoding.UTF8.GetString(Base64Url.DecodeFromChars(encoded));
    }

    private static string PendingCredentialId(AccountRecovery row)
    {
        return JsonSerializer.Deserialize<PendingRecoveryPasskey>(row.PendingPasskey!)!.CredentialId;
    }

    private static async Task<IReadOnlyList<byte[]>> StoredCredentialIdsAsync(IntegrationFixture fixture)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.UserPasskeys.AsNoTracking().Select(passkey => passkey.CredentialId).ToListAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<HttpStatusCode> SignInStatusAsync(ApiFactory api, Guid accountId, SoftwareAuthenticator authenticator)
    {
        using ApiSession session = new(api);
        string options = await SignInFlow.CreateOptionsAsync(session).ConfigureAwait(false);
        using HttpResponseMessage response = await SignInFlow.SignInAsync(session, authenticator.Get(options, accountId.ToString())).ConfigureAwait(false);

        return response.StatusCode;
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, Guid AccountId, string RecoveryKey)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        (Guid accountId, string key) = await RecoveryFlow.CreateRecoverableAccountAsync(api, fixture, Email).ConfigureAwait(false);

        return (fixture, api, accountId, key);
    }
}