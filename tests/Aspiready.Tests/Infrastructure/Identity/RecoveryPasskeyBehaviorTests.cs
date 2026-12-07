using System.Buffers.Text;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Infrastructure.Identity;

[Trait("Category", "Integration")]
public sealed class RecoveryPasskeyBehaviorTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task CreationOptionsRequireUserVerificationAndADiscoverableCredential()
    {
        (ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        PasskeyCeremony ceremony = new(api.Services);

        string options = await CreateOptionsAsync(ceremony, accountId).ConfigureAwait(true);
        using JsonDocument document = JsonDocument.Parse(options);
        JsonElement selection = document.RootElement.GetProperty("authenticatorSelection");

        Assert.Equal("required", selection.GetProperty("userVerification").GetString());
        Assert.Equal("required", selection.GetProperty("residentKey").GetString());
        Assert.Equal("localhost", document.RootElement.GetProperty("rp").GetProperty("id").GetString());
        Assert.Equal(accountId.ToString(), UserHandle(document.RootElement));
    }

    [Fact]
    public async Task CreationOptionsListTheAccountPasskeysInTheExcludeList()
    {
        (ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator existing = new();
        await AttachAsync(api.Services, accountId, existing).ConfigureAwait(true);
        PasskeyCeremony ceremony = new(api.Services);

        string options = await CreateOptionsAsync(ceremony, accountId).ConfigureAwait(true);
        using JsonDocument document = JsonDocument.Parse(options);

        JsonElement excluded = document.RootElement.GetProperty("excludeCredentials");

        Assert.Equal(1, excluded.GetArrayLength());
        Assert.Equal(Base64Url.EncodeToString(existing.CredentialId), excluded[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task AttestationRejectsACredentialThatAnAccountAlreadyHolds()
    {
        (ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator existing = new();
        await AttachAsync(api.Services, accountId, existing).ConfigureAwait(true);
        PasskeyCeremony ceremony = new(api.Services);
        string options = await CreateOptionsAsync(ceremony, accountId).ConfigureAwait(true);

        PasskeyAttestationResult attestation = await AttestAsync(ceremony, existing.Create(options)).ConfigureAwait(true);

        Assert.False(attestation.Succeeded);
    }

    [Fact]
    public async Task AttestationDoesNotDependOnTheExcludeListSentToTheBrowser()
    {
        (ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator existing = new();
        using SoftwareAuthenticator replacement = new();
        await AttachAsync(api.Services, accountId, existing).ConfigureAwait(true);
        PasskeyCeremony ceremony = new(api.Services);
        string options = await CreateOptionsAsync(ceremony, accountId).ConfigureAwait(true);
        JsonObject withoutExcludeList = JsonNode.Parse(options)!.AsObject();

        Assert.True(withoutExcludeList.Remove("excludeCredentials"));

        PasskeyAttestationResult attestation = await AttestAsync(ceremony, replacement.Create(withoutExcludeList.ToJsonString())).ConfigureAwait(true);

        Assert.True(attestation.Succeeded);
        Assert.Equal(accountId.ToString(), attestation.UserEntity?.Id);
    }

    [Fact]
    public async Task APendingPasskeySurvivesJsonAndOnlySignsInOnceAttached()
    {
        (ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator existing = new();
        using SoftwareAuthenticator replacement = new();
        await AttachAsync(api.Services, accountId, existing).ConfigureAwait(true);
        PasskeyCeremony ceremony = new(api.Services);
        string options = await CreateOptionsAsync(ceremony, accountId).ConfigureAwait(true);

        PasskeyAttestationResult attestation = await AttestAsync(ceremony, replacement.Create(options)).ConfigureAwait(true);

        Assert.True(attestation.Succeeded);
        Assert.Equal(accountId.ToString(), attestation.UserEntity?.Id);
        UserPasskeyInfo passkey = attestation.Passkey!;
        Assert.True(passkey.IsUserVerified);

        string stored = JsonSerializer.Serialize(PendingRecoveryPasskey.From(passkey));
        UserPasskeyInfo rebuilt = JsonSerializer.Deserialize<PendingRecoveryPasskey>(stored)!.ToPasskeyInfo();

        Assert.Equal(passkey.CredentialId, rebuilt.CredentialId);
        Assert.Equal(passkey.PublicKey, rebuilt.PublicKey);
        Assert.Equal(passkey.AttestationObject, rebuilt.AttestationObject);
        Assert.Equal(passkey.ClientDataJson, rebuilt.ClientDataJson);
        Assert.Equal(passkey.Transports, rebuilt.Transports);
        Assert.Equal(passkey.CreatedAt, rebuilt.CreatedAt);
        Assert.Equal(passkey.SignCount, rebuilt.SignCount);
        Assert.Equal(passkey.IsBackupEligible, rebuilt.IsBackupEligible);
        Assert.Equal(passkey.IsBackedUp, rebuilt.IsBackedUp);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(api, accountId, existing).ConfigureAwait(true));
        Assert.Equal(HttpStatusCode.BadRequest, await SignInStatusAsync(api, accountId, replacement).ConfigureAwait(true));

        _ = await PlatformScope.RunAsync(api.Services, async provider =>
        {
            Account account = (await provider.GetRequiredService<UserManager<Account>>().FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            await provider.GetRequiredService<IUserPasskeyStore<Account>>().AddOrUpdatePasskeyAsync(account, rebuilt, TestContext.Current.CancellationToken).ConfigureAwait(false);

            return account;
        }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(api, accountId, replacement).ConfigureAwait(true));
    }

    private static async Task<(ApiFactory Api, Guid AccountId)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(false);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, "recovery@example.test").ConfigureAwait(false);

        return (api, accountId);
    }

    private static async Task<string> CreateOptionsAsync(PasskeyCeremony ceremony, Guid accountId)
    {
        return await ceremony.RunAsync(signInManager => signInManager.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity
        {
            Id = accountId.ToString(),
            Name = "recovery@example.test",
            DisplayName = "Totp Person",
        })).ConfigureAwait(false);
    }

    private static async Task<PasskeyAttestationResult> AttestAsync(PasskeyCeremony ceremony, string credential)
    {
        return await ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAttestationAsync(credential)).ConfigureAwait(false);
    }

    private static async Task AttachAsync(IServiceProvider services, Guid accountId, SoftwareAuthenticator authenticator)
    {
        PasskeyCeremony ceremony = new(services);
        string options = await CreateOptionsAsync(ceremony, accountId).ConfigureAwait(false);
        PasskeyAttestationResult attestation = await AttestAsync(ceremony, authenticator.Create(options)).ConfigureAwait(false);
        Assert.True(attestation.Succeeded);

        _ = await PlatformScope.RunAsync(services, async provider =>
        {
            Account account = (await provider.GetRequiredService<UserManager<Account>>().FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            await provider.GetRequiredService<IUserPasskeyStore<Account>>().AddOrUpdatePasskeyAsync(account, attestation.Passkey!, TestContext.Current.CancellationToken).ConfigureAwait(false);

            return account;
        }).ConfigureAwait(false);
    }

    private static async Task<HttpStatusCode> SignInStatusAsync(ApiFactory api, Guid accountId, SoftwareAuthenticator authenticator)
    {
        using ApiSession session = new(api);
        string options = await SignInFlow.CreateOptionsAsync(session).ConfigureAwait(false);
        using HttpResponseMessage response = await SignInFlow.SignInAsync(session, authenticator.Get(options, accountId.ToString())).ConfigureAwait(false);

        return response.StatusCode;
    }

    private static string? UserHandle(JsonElement options)
    {
        string encoded = options.GetProperty("user").GetProperty("id").GetString()!;

        return System.Text.Encoding.UTF8.GetString(Base64Url.DecodeFromChars(encoded));
    }
}