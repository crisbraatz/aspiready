using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Accounts.GrantPlatformAdministrator;

[Trait("Category", "Integration")]
public sealed class GrantPlatformAdministratorTests : IAsyncLifetime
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
    public async Task GrantingChangesTheRowBumpsTheVersionAuditsNotifiesAndConsumesTheGrant()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        (SignInAccount actor, ApiSession session) = await PlatformAccountChangeSupport.SignInInstallerAsync(fixture, api).ConfigureAwait(true);
        using SignInAccount actorScope = actor;
        using ApiSession actorSession = session;
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "tiago@example.test", "Tiago Target", platformAdministrator: false).ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);
        Guid grantId = await GrantFlow.GrantedForAsync(actorSession, actorScope, SensitiveOperations.PlatformAdministratorGrant, target.ToString()).ConfigureAwait(true);

        using HttpResponseMessage response = await PlatformAccountChangeSupport.GrantAdministratorAsync(actorSession, target, PlatformAccountChangeSupport.IfMatch(before), grantId).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(body.RootElement.GetProperty("isPlatformAdministrator").GetBoolean());
        Assert.Equal(before.AdministrationVersion + 1, body.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(GrantState.Consumed, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
        AuditEntry entry = Assert.Single(await PlatformAccountChangeSupport.AuditAsync(fixture, AuditActions.PlatformAdministratorGranted).ConfigureAwait(true));
        Assert.Equal(actorScope.AccountId, entry.ActorAccountId);
        Assert.Equal(target, entry.SubjectId);
        Assert.True(await PlatformAccountChangeSupport.IsAdministratorAsync(fixture, target).ConfigureAwait(true));
        using HttpResponseMessage reach = await ApiSessionFor(api, target, fixture).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.OK, reach.StatusCode);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the notification is delivered").ConfigureAwait(true);
        Assert.Equal("tiago@example.test", fixture.Emails.Delivered[0].RecipientAddress);
    }

    [Fact]
    public async Task AGrantForAnotherTargetAnotherActionOrAReplayAnswers403AndChangesNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        (SignInAccount actor, ApiSession session) = await PlatformAccountChangeSupport.SignInInstallerAsync(fixture, api).ConfigureAwait(true);
        using SignInAccount actorScope = actor;
        using ApiSession actorSession = session;
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "tiago@example.test", "Tiago Target", platformAdministrator: false).ConfigureAwait(true);
        Guid another = await PlatformAccountSeed.AddAsync(fixture, api, "other@example.test", "Otto Other").ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);
        string ifMatch = PlatformAccountChangeSupport.IfMatch(before);
        Guid forAnotherTarget = await GrantFlow.GrantedForAsync(actorSession, actorScope, SensitiveOperations.PlatformAdministratorGrant, another.ToString(), signCount: 1).ConfigureAwait(true);
        Guid forAnotherAction = await GrantFlow.GrantedForAsync(actorSession, actorScope, SensitiveOperations.PlatformAdministratorRevoke, target.ToString(), signCount: 2).ConfigureAwait(true);
        Guid unfinished = (await GrantFlow.BeginSucceededAsync(actorSession, SensitiveOperations.TotpEnable).ConfigureAwait(true)).GrantId;

        foreach (Guid grantId in new Guid[] { forAnotherTarget, forAnotherAction, unfinished, Guid.CreateVersion7() })
        {
            using HttpResponseMessage response = await PlatformAccountChangeSupport.GrantAdministratorAsync(actorSession, target, ifMatch, grantId).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        }

        Guid valid = await GrantFlow.GrantedForAsync(actorSession, actorScope, SensitiveOperations.PlatformAdministratorGrant, target.ToString(), signCount: 3).ConfigureAwait(true);
        using HttpResponseMessage first = await PlatformAccountChangeSupport.GrantAdministratorAsync(actorSession, target, ifMatch, valid).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Account after = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);
        using HttpResponseMessage replay = await PlatformAccountChangeSupport.GrantAdministratorAsync(actorSession, target, PlatformAccountChangeSupport.IfMatch(after), valid).ConfigureAwait(true);

        using JsonDocument replayProblem = await ProblemAssert.HoldsAsync(replay, HttpStatusCode.PreconditionFailed, "account.versionMismatch").ConfigureAwait(true);
        Assert.Equal(GrantState.Consumed, (await GrantFlow.LoadAsync(fixture, valid).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AnActorWithTotpNeedsTheCodeStepBeforeTheGrantIsUsable()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        (SignInAccount actor, ApiSession session) = await PlatformAccountChangeSupport.SignInInstallerAsync(fixture, api).ConfigureAwait(true);
        using SignInAccount actorScope = actor;
        using ApiSession actorSession = session;
        string key = await TotpSeed.EnableAsync(api.Services, actorScope.AccountId).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "tiago@example.test", "Tiago Target").ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);
        string ifMatch = PlatformAccountChangeSupport.IfMatch(before);
        Guid passkeyOnly = await GrantFlow.GrantedForAsync(actorSession, actorScope, SensitiveOperations.PlatformAdministratorGrant, target.ToString(), signCount: 1).ConfigureAwait(true);

        using HttpResponseMessage early = await PlatformAccountChangeSupport.GrantAdministratorAsync(actorSession, target, ifMatch, passkeyOnly).ConfigureAwait(true);
        Guid complete = await GrantFlow.GrantedForAsync(actorSession, actorScope, SensitiveOperations.PlatformAdministratorGrant, target.ToString(), signCount: 2, totpKey: key).ConfigureAwait(true);
        using HttpResponseMessage accepted = await PlatformAccountChangeSupport.GrantAdministratorAsync(actorSession, target, ifMatch, complete).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(early, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    [Fact]
    public async Task AMissingGrantAnswers403GrantRequired()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "tiago@example.test", "Tiago Target", platformAdministrator: false).ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);

        using HttpResponseMessage response = await PlatformAccountChangeSupport.GrantAdministratorAsync(administrator.Session, target, PlatformAccountChangeSupport.IfMatch(before), grantId: null).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "grant.required").ConfigureAwait(true);
        await PlatformAccountChangeContract.AssertUnchangedAsync(fixture, target, before, targetIsAdministrator: false).ConfigureAwait(true);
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
    [InlineData("abc")]
    [InlineData("99")]
    public async Task AMissingMalformedOrStaleVersionIsRefusedWith412(string? ifMatch)
    {
        await PlatformAccountChangeContract.VersionMismatchAsync(Call, AccountStatus.Active, targetIsAdministrator: false, ifMatch).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAccountThatDoesNotFitTheChangeAnswers412()
    {
        await PlatformAccountChangeContract.StatusThatNoLongerFitsAnswers412Async(Call, AccountStatus.Blocked, targetIsAdministrator: false).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAdministratorCannotChangeTheirOwnAccess()
    {
        await PlatformAccountChangeContract.SelfAsync(Call).ConfigureAwait(true);
    }

    [Fact]
    public async Task TheAntiforgeryTokenIsRequired()
    {
        await PlatformAccountChangeContract.AntiforgeryIsRequiredAsync(Call, AccountStatus.Active, targetIsAdministrator: false).ConfigureAwait(true);
    }

    private static Task<HttpResponseMessage> Call(ApiSession session, Guid target, string? ifMatch, bool withAntiforgery)
    {
        return PlatformAccountChangeSupport.GrantAdministratorAsync(session, target, ifMatch, Guid.CreateVersion7(), withAntiforgery);
    }

    private static async Task<HttpResponseMessage> ApiSessionFor(ApiFactory api, Guid accountId, IntegrationFixture fixture)
    {
        StartedDeviceSession started = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(false);
        using ApiSession session = await SessionSeed.SignedInAsync(api, started).ConfigureAwait(false);

        return await session.GetAsync("/api/platform/organizations").ConfigureAwait(false);
    }
}