using System.Globalization;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Platform.Accounts;

internal static class PlatformAccountChangeSupport
{
    public const string AccountsPath = "/api/platform/accounts";

    public static async Task<Account> ReadAsync(IntegrationFixture fixture, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.AsNoTracking().SingleAsync(account => account.Id == accountId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task<bool> IsAdministratorAsync(IntegrationFixture fixture, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.PlatformAdministrators.AnyAsync(administrator => administrator.AccountId == accountId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task<AuditEntry[]> AuditAsync(IntegrationFixture fixture, string action)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.AuditEntries.AsNoTracking().Where(entry => entry.Action == action).ToArrayAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static string IfMatch(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);

        return account.AdministrationVersion.ToString(CultureInfo.InvariantCulture);
    }

    public static async Task<HttpResponseMessage> BlockAsync(ApiSession session, Guid target, string? ifMatch, bool withAntiforgery = true)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.RequestAsync(HttpMethod.Post, $"{AccountsPath}/{target}/block", body: null, withAntiforgery, ifMatch).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> UnblockAsync(ApiSession session, Guid target, string? ifMatch, bool withAntiforgery = true)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.RequestAsync(HttpMethod.Delete, $"{AccountsPath}/{target}/block", body: null, withAntiforgery, ifMatch).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> GrantAdministratorAsync(ApiSession session, Guid target, string? ifMatch, Guid? grantId, bool withAntiforgery = true)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.RequestAsync(HttpMethod.Post, $"{AccountsPath}/{target}/platform-administrator", new { grantId }, withAntiforgery, ifMatch).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> RevokeAdministratorAsync(ApiSession session, Guid target, string? ifMatch, Guid? grantId, bool withAntiforgery = true)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.RequestAsync(HttpMethod.Post, $"{AccountsPath}/{target}/platform-administrator/revocation", new { grantId }, withAntiforgery, ifMatch).ConfigureAwait(false);
    }

    public static async Task<(SignInAccount Account, ApiSession Session)> SignInInstallerAsync(IntegrationFixture fixture, ApiFactory api)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(api);

        SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(false);
        StartedDeviceSession started = await SessionSeed.StartAsync(fixture, account.AccountId).ConfigureAwait(false);

        return (account, await SessionSeed.SignedInAsync(api, started).ConfigureAwait(false));
    }

    public static async Task BlockThroughThePlatformAsync(IntegrationFixture fixture, SeededAccount administrator, Guid target)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(administrator);

        Account account = await ReadAsync(fixture, target).ConfigureAwait(false);
        using HttpResponseMessage response = await BlockAsync(administrator.Session, target, IfMatch(account)).ConfigureAwait(false);

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }

    public static async Task<SeededAccount> SignInAdministratorAsync(IntegrationFixture fixture, ApiFactory api, string email = "platform-admin@example.test")
    {
        return await PlatformAdministratorSeed.SignedInAsync(fixture, api, email, name: "Zed Platform").ConfigureAwait(false);
    }

    public static async Task<PlatformAdministrator?> AdministratorRowAsync(IntegrationFixture fixture, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.PlatformAdministrators.AsNoTracking().SingleOrDefaultAsync(administrator => administrator.AccountId == accountId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}