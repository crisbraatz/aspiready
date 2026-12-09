using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Email;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Platform.Accounts.UnblockAccount;

[Trait("Category", "Integration")]
public sealed class UnblockAccountTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await PlatformAccountChangeContract.InitializeAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task UnblockingABlockedAccountRestoresItAuditsAndNotifies()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "tiago@example.test", "Tiago Target", AccountStatus.Blocked).ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);

        using HttpResponseMessage response = await PlatformAccountChangeSupport.UnblockAsync(administrator.Session, target, PlatformAccountChangeSupport.IfMatch(before)).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("active", body.RootElement.GetProperty("status").GetString());
        Assert.Equal(before.AdministrationVersion + 1, body.RootElement.GetProperty("version").GetInt32());
        Account after = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);
        Assert.Equal(AccountStatus.Active, after.Status);
        AuditEntry entry = Assert.Single(await PlatformAccountChangeSupport.AuditAsync(fixture, AuditActions.AccountUnblocked).ConfigureAwait(true));
        Assert.Equal(administrator.AccountId, entry.ActorAccountId);
        Assert.Equal(target, entry.SubjectId);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the notification is delivered").ConfigureAwait(true);
        EmailContent email = fixture.Emails.Delivered[0];
        Assert.Equal("tiago@example.test", email.RecipientAddress);
        Assert.DoesNotContain("Zed Platform", email.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnblockingEndsASessionLeftBehindByTheSignInBlockRace()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "tiago@example.test", "Tiago Target", AccountStatus.Blocked).ConfigureAwait(true);
        StartedDeviceSession leftBehind = await SessionSeed.StartAsync(fixture, target).ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);

        using HttpResponseMessage response = await PlatformAccountChangeSupport.UnblockAsync(administrator.Session, target, PlatformAccountChangeSupport.IfMatch(before)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(0, await platform.DeviceSessions.CountAsync(session => session.AccountId == target, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }

        using ApiSession revived = await SessionSeed.SignedInAsync(api, leftBehind).ConfigureAwait(true);
        using HttpResponseMessage sessions = await revived.GetAsync("/api/account/sessions").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.Unauthorized, sessions.StatusCode);
    }

    [Fact]
    public async Task ForbiddenForANonAdministrator()
    {
        await PlatformAccountChangeContract.ForbiddenForANonAdministratorAsync(Call, AccountStatus.Blocked, targetIsAdministrator: false).ConfigureAwait(true);
    }

    [Fact]
    public async Task UnauthenticatedWhenTheCallerWasBlocked()
    {
        await PlatformAccountChangeContract.UnauthenticatedWhenTheAdministratorIsBlockedAsync(Call, AccountStatus.Blocked, targetIsAdministrator: false).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnUnknownAccountIsNotFound()
    {
        await PlatformAccountChangeContract.NotFoundForAnUnknownAccountAsync(Call).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("99")]
    public async Task AMissingMalformedOrStaleVersionIsRefusedWith412(string? ifMatch)
    {
        await PlatformAccountChangeContract.VersionMismatchAsync(Call, AccountStatus.Blocked, targetIsAdministrator: false, ifMatch).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAccountThatIsActiveAnswers412()
    {
        await PlatformAccountChangeContract.StatusThatNoLongerFitsAnswers412Async(Call, AccountStatus.Active, targetIsAdministrator: false).ConfigureAwait(true);
    }

    [Fact]
    public async Task TheAntiforgeryTokenIsRequired()
    {
        await PlatformAccountChangeContract.AntiforgeryIsRequiredAsync(Call, AccountStatus.Blocked, targetIsAdministrator: false).ConfigureAwait(true);
    }

    private static Task<HttpResponseMessage> Call(ApiSession session, Guid target, string? ifMatch, bool withAntiforgery)
    {
        return PlatformAccountChangeSupport.UnblockAsync(session, target, ifMatch, withAntiforgery);
    }
}