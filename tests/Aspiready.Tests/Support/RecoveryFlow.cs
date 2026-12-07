using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.RecoveryKey;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Support;

internal static class RecoveryFlow
{
    public const string Path = "/api/auth/recovery";

    public const string CodePath = "/api/auth/recovery/code";

    public const string ProofPath = "/api/auth/recovery/proof";

    public const string PasskeyOptionsPath = "/api/auth/recovery/passkey-creation-options";

    public const string PasskeyPath = "/api/auth/recovery/passkey";

    public const string TotpPath = "/api/auth/recovery/totp";

    public const string TotpConfirmationPath = "/api/auth/recovery/totp/confirmation";

    public const string CompletionPath = "/api/auth/recovery/completion";

    public const string Cookie = "__Host-aspiready-recovery";

    public static async Task PrepareAsync(IntegrationFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        await fixture.DiscardWorkerAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.RecoveryCodeEmailQueue).ConfigureAwait(false);
    }

    public static async Task<Guid> CreateAccountAsync(ApiFactory api, IntegrationFixture fixture, string email, AccountStatus status = AccountStatus.Active, bool emailConfirmed = true)
    {
        (Guid accountId, _) = await CreateRecoverableAccountAsync(api, fixture, email, status, emailConfirmed).ConfigureAwait(false);

        return accountId;
    }

    public static async Task<(Guid AccountId, string RecoveryKey)> CreateRecoverableAccountAsync(
        ApiFactory api,
        IntegrationFixture fixture,
        string email,
        AccountStatus status = AccountStatus.Active,
        bool emailConfirmed = true,
        bool twoFactorEnabled = false)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(fixture);

        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(false);
        GeneratedRecoveryKey key = RecoveryKeyGenerator.Generate();

        Guid accountId = await PlatformScope.RunAsync(api.Services, async provider =>
        {
            Account account = new()
            {
                Id = Guid.CreateVersion7(),
                UserName = email,
                Email = email,
                EmailConfirmed = emailConfirmed,
                Name = "Recovery Person",
                Language = "en",
                Status = status,
                TwoFactorEnabled = twoFactorEnabled,
                RecoveryKeyHash = key.Hash,
                RecoveryKeyCreatedAt = fixture.Time.GetStorableUtcNow(),
                CreatedAt = fixture.Time.GetStorableUtcNow(),
            };

            IdentityResult created = await provider.GetRequiredService<UserManager<Account>>().CreateAsync(account).ConfigureAwait(false);
            Assert.True(created.Succeeded);

            return account.Id;
        }).ConfigureAwait(false);

        return (accountId, key.Value);
    }

    public static async Task IssueCodeAsync(IntegrationFixture fixture, string code, TimeSpan? age = null, Guid? recoveryId = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentException.ThrowIfNullOrEmpty(code);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            AccountRecovery recovery = await platform.AccountRecoveries.SingleAsync(candidate => recoveryId == null || candidate.Id == recoveryId, TestContext.Current.CancellationToken).ConfigureAwait(false);
            recovery.CodeHash = RecoveryCode.Hash(recovery.Id, code);
            recovery.CodeIssuedAt = fixture.Time.GetStorableUtcNow() - (age ?? TimeSpan.Zero);
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task<HttpResponseMessage> ProofAsync(ApiSession session, string? code, string? recoveryKey)
    {
        ArgumentNullException.ThrowIfNull(session);

        await EnsureAntiforgeryAsync(session).ConfigureAwait(false);

        return await session.PostAsync(ProofPath, new { code, recoveryKey }).ConfigureAwait(false);
    }

    public static async Task<ApiSession> OpenSessionAsync(ApiFactory api, IntegrationFixture fixture, string email, string recoveryKey, string code = "042917")
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(fixture);

        ApiSession session = await StartedAsync(api, email).ConfigureAwait(false);
        await IssueCodeAsync(fixture, code).ConfigureAwait(false);
        using HttpResponseMessage response = await ProofAsync(session, code, recoveryKey).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return session;
    }

    public static async Task AttachPasskeyAsync(IServiceProvider services, Guid accountId, string email, SoftwareAuthenticator authenticator)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(authenticator);

        PasskeyCeremony ceremony = new(services);

        string options = await ceremony.RunAsync(signInManager => signInManager.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity
        {
            Id = accountId.ToString(),
            Name = email,
            DisplayName = "Recovery Person",
        })).ConfigureAwait(false);

        PasskeyAttestationResult attestation = await ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAttestationAsync(authenticator.Create(options))).ConfigureAwait(false);
        Assert.True(attestation.Succeeded);

        _ = await PlatformScope.RunAsync(services, async provider =>
        {
            Account account = (await provider.GetRequiredService<UserManager<Account>>().FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            await provider.GetRequiredService<IUserPasskeyStore<Account>>().AddOrUpdatePasskeyAsync(account, attestation.Passkey!, TestContext.Current.CancellationToken).ConfigureAwait(false);

            return account;
        }).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> PasskeyOptionsAsync(ApiSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        await EnsureAntiforgeryAsync(session).ConfigureAwait(false);

        return await session.PostAsync(PasskeyOptionsPath, body: null).ConfigureAwait(false);
    }

    public static async Task<string> PasskeyOptionsJsonAsync(ApiSession session)
    {
        using HttpResponseMessage response = await PasskeyOptionsAsync(session).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> RegisterPasskeyAsync(ApiSession session, string? credential)
    {
        ArgumentNullException.ThrowIfNull(session);

        await EnsureAntiforgeryAsync(session).ConfigureAwait(false);

        return await session.PostAsync(PasskeyPath, new { credential }).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> StartTotpAsync(ApiSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        await EnsureAntiforgeryAsync(session).ConfigureAwait(false);

        return await session.PostAsync(TotpPath, body: null).ConfigureAwait(false);
    }

    public static async Task<string> StartTotpKeyAsync(ApiSession session)
    {
        using HttpResponseMessage response = await StartTotpAsync(session).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));

        return body.RootElement.GetProperty("manualKey").GetString()!.Replace(" ", string.Empty, StringComparison.Ordinal);
    }

    public static async Task<HttpResponseMessage> ConfirmTotpAsync(ApiSession session, string? code)
    {
        ArgumentNullException.ThrowIfNull(session);

        await EnsureAntiforgeryAsync(session).ConfigureAwait(false);

        return await session.PostAsync(TotpConfirmationPath, new { code }).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> CompleteAsync(ApiSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        await EnsureAntiforgeryAsync(session).ConfigureAwait(false);

        return await session.PostAsync(CompletionPath, body: null).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> StartAsync(ApiSession session, string? email)
    {
        ArgumentNullException.ThrowIfNull(session);

        await EnsureAntiforgeryAsync(session).ConfigureAwait(false);

        return await session.PostAsync(Path, new { email }).ConfigureAwait(false);
    }

    public static async Task<ApiSession> StartedAsync(ApiFactory api, string email, string? clientAddress = null)
    {
        ArgumentNullException.ThrowIfNull(api);

        ApiSession session = new(api, clientAddress);
        using HttpResponseMessage response = await StartAsync(session, email).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.NotNull(session.CookieValue(Cookie));

        return session;
    }

    public static async Task<HttpResponseMessage> ResendAsync(ApiSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        await EnsureAntiforgeryAsync(session).ConfigureAwait(false);

        return await session.PostAsync(CodePath, body: null).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> DeleteAsync(ApiSession session, bool withAntiforgery = true)
    {
        ArgumentNullException.ThrowIfNull(session);

        using HttpRequestMessage request = new(HttpMethod.Delete, new Uri(Path, UriKind.Relative));
        string? token = session.CookieValue(ApiSession.AntiforgeryCookie);

        if (withAntiforgery && token is not null)
        {
            request.Headers.Add(ApiSession.AntiforgeryHeader, token);
        }

        return await session.SendAsync(request).ConfigureAwait(false);
    }

    public static async Task AssertQueuedCodeEmailsAsync(IntegrationFixture fixture, int expected)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        int queued = 0;

        if (expected > 0)
        {
            await Eventually.HoldsAsync(
                async () =>
                {
                    queued += await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.RecoveryCodeEmailQueue).ConfigureAwait(false);

                    return queued >= expected;
                },
                $"{expected} recovery code messages are queued").ConfigureAwait(false);
        }

        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken).ConfigureAwait(false);
        queued += await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.RecoveryCodeEmailQueue).ConfigureAwait(false);

        Assert.Equal(expected, queued);
    }

    public static async Task<IReadOnlyList<AccountRecovery>> RecoveriesAsync(IntegrationFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.AccountRecoveries.AsNoTracking().OrderBy(recovery => recovery.CreatedAt).ThenBy(recovery => recovery.Id).ToListAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task UpdateAsync(IntegrationFixture fixture, string assignments)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentException.ThrowIfNullOrEmpty(assignments);

        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"AccountRecoveries\" SET {assignments}", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task EnsureAntiforgeryAsync(ApiSession session)
    {
        if (session.CookieValue(ApiSession.AntiforgeryCookie) is null)
        {
            await session.RefreshAntiforgeryAsync().ConfigureAwait(false);
        }
    }
}