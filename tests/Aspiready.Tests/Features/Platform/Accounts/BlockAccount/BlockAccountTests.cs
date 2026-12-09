using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Platform.Accounts.BlockAccount;

[Trait("Category", "Integration")]
public sealed class BlockAccountTests : IAsyncLifetime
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
    public async Task BlockingAnActiveAccountBlocksAuditsNotifiesAndEndsItsSessionsAtOnce()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "tiago@example.test", "Tiago Target").ConfigureAwait(true);
        StartedDeviceSession started = await SessionSeed.StartAsync(fixture, target).ConfigureAwait(true);
        using ApiSession targetSession = await SessionSeed.SignedInAsync(api, started).ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);
        using HttpResponseMessage beforeAccess = await targetSession.GetAsync("/api/account/sessions").ConfigureAwait(true);

        using HttpResponseMessage response = await PlatformAccountChangeSupport.BlockAsync(administrator.Session, target, PlatformAccountChangeSupport.IfMatch(before)).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
        using HttpResponseMessage afterAccess = await targetSession.GetAsync("/api/account/sessions").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, beforeAccess.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("blocked", body.RootElement.GetProperty("status").GetString());
        Assert.Equal(before.AdministrationVersion + 1, body.RootElement.GetProperty("version").GetInt32());
        using JsonDocument problem = await ProblemAssert.HoldsAsync(afterAccess, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        Account after = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);
        Assert.Equal(AccountStatus.Blocked, after.Status);
        AuditEntry entry = Assert.Single(await PlatformAccountChangeSupport.AuditAsync(fixture, AuditActions.AccountBlocked).ConfigureAwait(true));
        Assert.Equal(administrator.AccountId, entry.ActorAccountId);
        Assert.Equal(target, entry.SubjectId);
        Assert.Null(entry.OrganizationId);
        Assert.Equal(fixture.Time.GetStorableUtcNow(), entry.OccurredAt);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the notification is delivered").ConfigureAwait(true);
        EmailContent email = fixture.Emails.Delivered[0];
        Assert.Equal("tiago@example.test", email.RecipientAddress);
        Assert.DoesNotContain("Zed Platform", email.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("platform-admin@example.test", email.TextBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BlockingEndsEverySessionAndPendingSignInStepButKeepsMemberships()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "tiago@example.test", "Tiago Target").ConfigureAwait(true);
        _ = await SessionSeed.StartAsync(fixture, target).ConfigureAwait(true);
        _ = await SessionSeed.StartAsync(fixture, target, SessionSeed.FirefoxOnLinux).ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);

        using HttpResponseMessage response = await PlatformAccountChangeSupport.BlockAsync(administrator.Session, target, PlatformAccountChangeSupport.IfMatch(before)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(0, await platform.DeviceSessions.CountAsync(session => session.AccountId == target, TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(0, await platform.SignInChallenges.CountAsync(challenge => challenge.AccountId == target, TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(1, await platform.DeviceSessions.CountAsync(session => session.AccountId == administrator.AccountId, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task ABlockedAccountCannotStartRecoveryOrSignInAndTheRefusalIsGeneric()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "tiago@example.test", "Tiago Target").ConfigureAwait(true);
        await PlatformAccountChangeSupport.BlockThroughThePlatformAsync(fixture, administrator, target).ConfigureAwait(true);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the notification is delivered").ConfigureAwait(true);
        fixture.Emails.Clear();

        using ApiSession recovery = new(api);
        using HttpResponseMessage started = await RecoveryFlow.StartAsync(recovery, "tiago@example.test").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        await Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken).ConfigureAwait(true);
        Assert.Empty(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task ForbiddenForANonAdministrator()
    {
        await PlatformAccountChangeContract.ForbiddenForANonAdministratorAsync(Call, AccountStatus.Active, targetIsAdministrator: false).ConfigureAwait(true);
    }

    [Fact]
    public async Task UnauthenticatedWhenTheCallerWasBlocked()
    {
        await PlatformAccountChangeContract.UnauthenticatedWhenTheAdministratorIsBlockedAsync(Call, AccountStatus.Active, targetIsAdministrator: false).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnUnknownAccountIsNotFound()
    {
        await PlatformAccountChangeContract.NotFoundForAnUnknownAccountAsync(Call).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("99")]
    public async Task AMissingMalformedOrStaleVersionIsRefusedWith412(string? ifMatch)
    {
        await PlatformAccountChangeContract.VersionMismatchAsync(Call, AccountStatus.Active, targetIsAdministrator: false, ifMatch).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAccountThatIsAlreadyBlockedAnswers412()
    {
        await PlatformAccountChangeContract.StatusThatNoLongerFitsAnswers412Async(Call, AccountStatus.Blocked, targetIsAdministrator: false).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAdministratorCannotBlockThemselves()
    {
        await PlatformAccountChangeContract.SelfAsync(Call).ConfigureAwait(true);
    }

    [Fact]
    public async Task TheAntiforgeryTokenIsRequired()
    {
        await PlatformAccountChangeContract.AntiforgeryIsRequiredAsync(Call, AccountStatus.Active, targetIsAdministrator: false).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnotherAdministratorCanBeBlockedAndKeepsTheirRow()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "other@example.test", "Otto Other", platformAdministrator: true).ConfigureAwait(true);

        await PlatformAccountChangeSupport.BlockThroughThePlatformAsync(fixture, administrator, target).ConfigureAwait(true);

        Assert.True(await PlatformAccountChangeSupport.IsAdministratorAsync(fixture, target).ConfigureAwait(true));
    }

    private static Task<HttpResponseMessage> Call(ApiSession session, Guid target, string? ifMatch, bool withAntiforgery)
    {
        return PlatformAccountChangeSupport.BlockAsync(session, target, ifMatch, withAntiforgery);
    }
}