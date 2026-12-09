using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Support;

internal static class GrantFlow
{
    public const string GrantsPath = "/api/account/grants";

    public static async Task<HttpResponseMessage> BeginAsync(ApiSession session, string action, string? resourceId = null)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.PostAsync(GrantsPath, new { action, resourceId }).ConfigureAwait(false);
    }

    public static async Task<(Guid GrantId, string Options)> BeginSucceededAsync(ApiSession session, string action)
    {
        ArgumentNullException.ThrowIfNull(session);

        using HttpResponseMessage response = await BeginAsync(session, action).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));

        return (body.RootElement.GetProperty("grantId").GetGuid(), body.RootElement.GetProperty("passkeyOptions").GetRawText());
    }

    public static async Task<HttpResponseMessage> PasskeyAsync(ApiSession session, Guid grantId, string credential)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.PostAsync($"{GrantsPath}/{grantId}/passkey", new { credential }).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> CodeAsync(ApiSession session, Guid grantId, string? code)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.PostAsync($"{GrantsPath}/{grantId}/code", new { code }).ConfigureAwait(false);
    }

    public static async Task<Guid> GrantedAsync(IntegrationFixture fixture, ApiSession session, SignInAccount account, string action, uint signCount = 1)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(account);

        (Guid grantId, string options) = await BeginSucceededAsync(session, action).ConfigureAwait(false);
        using HttpResponseMessage response = await PasskeyAsync(session, grantId, account.Authenticator.Get(options, account.AccountId.ToString(), signCount)).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return grantId;
    }

    public static async Task<Guid> GrantedForAsync(ApiSession session, SignInAccount account, string action, string resourceId, uint signCount = 1, string? totpKey = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(account);

        using HttpResponseMessage begun = await BeginAsync(session, action, resourceId).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.Created, begun.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await begun.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));
        Guid grantId = body.RootElement.GetProperty("grantId").GetGuid();
        string options = body.RootElement.GetProperty("passkeyOptions").GetRawText();
        using HttpResponseMessage passkey = await PasskeyAsync(session, grantId, account.Authenticator.Get(options, account.AccountId.ToString(), signCount)).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.OK, passkey.StatusCode);

        if (totpKey is not null)
        {
            using HttpResponseMessage code = await CodeAsync(session, grantId, TotpSeed.CurrentCode(totpKey)).ConfigureAwait(false);
            Assert.Equal(HttpStatusCode.NoContent, code.StatusCode);
        }

        return grantId;
    }

    public static async Task<Guid> SeedGrantedAsync(IntegrationFixture fixture, Guid accountId, string action, string resourceId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        DateTimeOffset now = fixture.Time.GetStorableUtcNow();
        SensitiveOperationGrant grant = new()
        {
            Id = Guid.CreateVersion7(now),
            AccountId = accountId,
            Action = action,
            ResourceId = resourceId,
            OrganizationId = null,
            State = GrantState.Granted,
            CreatedAt = now,
            ExpiresAt = now + SensitiveOperationGrant.Lifetime,
        };

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.SensitiveOperationGrants.Add(grant);
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return grant.Id;
    }

    public static async Task<SensitiveOperationGrant> LoadAsync(IntegrationFixture fixture, Guid grantId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.SensitiveOperationGrants.AsNoTracking().SingleAsync(grant => grant.Id == grantId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task<(Guid AccountId, SoftwareAuthenticator Authenticator)> CreateStrangerAsync(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        Guid accountId = await PlatformScope.CreateAccountAsync(services, "stranger-passkey@example.test").ConfigureAwait(false);
        SoftwareAuthenticator authenticator = new();

        _ = await PlatformScope.RunAsync(services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            UserPasskeyInfo passkey = new(authenticator.CredentialId, authenticator.CosePublicKey, DateTimeOffset.UnixEpoch, signCount: 0, transports: null, isUserVerified: true, isBackupEligible: false, isBackedUp: false, attestationObject: [], clientDataJson: []);
            IdentityResult added = await users.AddOrUpdatePasskeyAsync(account, passkey).ConfigureAwait(false);
            Assert.True(added.Succeeded);

            return account;
        }).ConfigureAwait(false);

        return (accountId, authenticator);
    }
}