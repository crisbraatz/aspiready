using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Email.ConfirmEmailChange;
using Aspiready.Core.Features.Accounts.Email.RequestEmailChange;
using Aspiready.Core.Features.Accounts.Grants.BeginGrant;
using Aspiready.Core.Features.Invitations.Acceptance.JoinOrganization;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Features.Organizations.Members;
using Aspiready.Tests.Features.Platform.Accounts;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Wolverine;

namespace Aspiready.Tests.Features.Accounts.Deletion;

[Trait("Category", "Integration")]
public sealed class DeletedAccountLockoutTests : IAsyncLifetime
{
    private const string Address = "former.person@example.test";

    public async ValueTask InitializeAsync()
    {
        await AccountDeletionFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TheOldSessionCookieOpensNoRouteOfTheAccountAreaTheEmailChangeOrTheGrants()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount deleter = await scenario.SignInAsync(Address).ConfigureAwait(true);
        string token = deleter.Session.CookieValue(SignInFlow.SessionCookie)!;
        using HttpResponseMessage deleted = await AccountDeletionFlow.DeleteAsync(fixture, deleter, Address).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using ApiSession replay = new(api);
        replay.AddCookie(SignInFlow.SessionCookie, token);
        await replay.RefreshAntiforgeryAsync().ConfigureAwait(true);
        (HttpMethod Method, string Path, object? Body)[] routes =
        [
            (HttpMethod.Get, "/api/account/profile", null),
            (HttpMethod.Get, AccountDeletionFlow.DeletionPath, null),
            (HttpMethod.Get, "/api/account/security", null),
            (HttpMethod.Put, "/api/account/name", new { name = "Someone Else" }),
            (HttpMethod.Put, "/api/account/language", new { language = "en" }),
            (HttpMethod.Post, EmailChangeFlow.Path, new { grantId = Guid.CreateVersion7(), email = "new@example.test" }),
            (HttpMethod.Post, EmailChangeFlow.ResendPath, null),
            (HttpMethod.Post, EmailChangeFlow.ConfirmationPath, new { code = "042917" }),
            (HttpMethod.Delete, EmailChangeFlow.Path, null),
            (HttpMethod.Post, GrantFlow.GrantsPath, new { action = "account.delete" }),
            (HttpMethod.Delete, AccountDeletionFlow.Path, new { grantId = Guid.CreateVersion7(), email = Address }),
            (HttpMethod.Get, scenario.MembersPath, null),
        ];

        foreach ((HttpMethod method, string path, object? body) in routes)
        {
            using HttpResponseMessage response = await replay.RequestAsync(method, path, body).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task AccountThatStillHoldsAPasskeyFailsPasskeySignInLikeAnUnknownCredential()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using SoftwareAuthenticator stranger = new();
        string unknown = await FailureAsync(api, options => stranger.Get(options, account.AccountId.ToString())).ConfigureAwait(true);
        await MarkDeletedAsync(fixture).ConfigureAwait(true);

        string deleted = await FailureAsync(api, options => account.Authenticator.Get(options, account.AccountId.ToString())).ConfigureAwait(true);

        Assert.Equal(unknown, deleted);
    }

    [Fact]
    public async Task ADeletedAccountDiscardsTheSignInChallengeAndCreatesNoSession()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        string key = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(true);
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);
        await MarkDeletedAsync(fixture).ConfigureAwait(true);

        using HttpResponseMessage response = await SignInFlow.PostCodeAsync(session, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "signIn.challengeInvalid").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(0, await platform.DeviceSessions.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task RecoveryTreatsADeletedAccountLikeAnUnknownAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        (_, string deletedKey) = await RecoveryFlow.CreateRecoverableAccountAsync(api, fixture, "deleted@example.test", AccountStatus.Deleted).ConfigureAwait(true);
        (_, string activeKey) = await RecoveryFlow.CreateRecoverableAccountAsync(api, fixture, "active@example.test").ConfigureAwait(true);

        string deleted = await WrongProofBodyAsync(api, fixture, "deleted@example.test", deletedKey).ConfigureAwait(true);
        string unknown = await WrongProofBodyAsync(api, fixture, "nobody@example.test", activeKey).ConfigureAwait(true);

        Assert.Equal(unknown, deleted);
        Assert.All(await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true), recovery => Assert.Equal(Core.Features.Accounts.Recovery.RecoveryStage.ProofPending, recovery.Stage));
    }

    [Fact]
    public async Task GrantsEmailChangesAndInvitationJoinRefuseADeletedAccount()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid accountId = await RecoveryFlow.CreateAccountAsync(api, fixture, Address, AccountStatus.Deleted).ConfigureAwait(true);
        Guid grantId = await AccountDeletionFlow.GrantAsync(fixture, accountId).ConfigureAwait(true);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        (BeginGrantResult grant, RequestEmailChangeResult request, ConfirmEmailChangeOutcome confirmation, JoinOrganizationResult join) = await PlatformScope.RunAsync(api.Services, async provider =>
        {
            IMessageBus bus = provider.GetRequiredService<IMessageBus>();

            return (
                await bus.InvokeAsync<BeginGrantResult>(new BeginGrantCommand(accountId, "account.delete", accountId.ToString(), "challenge-hash"), cancellationToken).ConfigureAwait(false),
                await bus.InvokeAsync<RequestEmailChangeResult>(new RequestEmailChangeCommand(accountId, grantId, "new@example.test", "email-hash", CodeDeliveryAllowed: true, "198.51.100.23"), cancellationToken).ConfigureAwait(false),
                await bus.InvokeAsync<ConfirmEmailChangeOutcome>(new ConfirmEmailChangeCommand(accountId, "042917", "198.51.100.23"), cancellationToken).ConfigureAwait(false),
                await bus.InvokeAsync<JoinOrganizationResult>(new JoinOrganizationCommand(Guid.CreateVersion7(), "token-hash", accountId, "198.51.100.23"), cancellationToken).ConfigureAwait(false));
        }).ConfigureAwait(true);

        Assert.Equal(BeginGrantOutcome.AccountNotFound, grant.Outcome);
        Assert.Equal(RequestEmailChangeOutcome.GrantInvalid, request.Outcome);
        Assert.Equal(ConfirmEmailChangeOutcome.CodeInvalid, confirmation);
        Assert.NotEqual(JoinOrganizationOutcome.Joined, join.Outcome);
        Assert.Empty(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task PlatformAndMembershipChangesTargetingATombstoneAreNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount platformAdministrator = await scenario.SignInPlatformAdministratorAsync("platform-admin@example.test").ConfigureAwait(true);
        using SeededAccount deleter = await scenario.SignInAsync(Address).ConfigureAwait(true);
        using HttpResponseMessage deleted = await AccountDeletionFlow.DeleteAsync(fixture, deleter, Address).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Account tombstone = await PlatformAccountChangeSupport.ReadAsync(fixture, deleter.AccountId).ConfigureAwait(true);
        string version = PlatformAccountChangeSupport.IfMatch(tombstone);
        Guid grant = await GrantFlow.SeedGrantedAsync(fixture, platformAdministrator.AccountId, Core.Features.Accounts.Grants.SensitiveOperations.PlatformAdministratorGrant, deleter.AccountId.ToString()).ConfigureAwait(true);

        HttpResponseMessage[] platformResponses =
        [
            await PlatformAccountChangeSupport.BlockAsync(platformAdministrator.Session, deleter.AccountId, version).ConfigureAwait(true),
            await PlatformAccountChangeSupport.UnblockAsync(platformAdministrator.Session, deleter.AccountId, version).ConfigureAwait(true),
            await PlatformAccountChangeSupport.GrantAdministratorAsync(platformAdministrator.Session, deleter.AccountId, version, grant).ConfigureAwait(true),
            await PlatformAccountChangeSupport.RevokeAdministratorAsync(platformAdministrator.Session, deleter.AccountId, version, grant).ConfigureAwait(true),
        ];

        try
        {
            foreach (HttpResponseMessage response in platformResponses)
            {
                using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
            }
        }
        finally
        {
            foreach (HttpResponseMessage response in platformResponses)
            {
                response.Dispose();
            }
        }

        using HttpResponseMessage platformDetail = await platformAdministrator.Session.GetAsync($"/api/platform/accounts/{deleter.AccountId}").ConfigureAwait(true);
        using HttpResponseMessage platformList = await platformAdministrator.Session.GetAsync("/api/platform/accounts").ConfigureAwait(true);
        using JsonDocument platformDetailProblem = await ProblemAssert.HoldsAsync(platformDetail, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
        using JsonDocument platformListBody = JsonDocument.Parse(await platformList.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.DoesNotContain(platformListBody.RootElement.GetProperty("items").EnumerateArray(), item => item.GetProperty("accountId").GetGuid() == deleter.AccountId);

        Membership membership = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, deleter.AccountId).ConfigureAwait(true);
        using HttpResponseMessage block = await scenario.Administrator.Session.RequestAsync(HttpMethod.Post, $"{scenario.MembersPath}/{deleter.AccountId}/block", new { }, ifMatch: MembershipChangeSupport.IfMatch(membership)).ConfigureAwait(true);
        using HttpResponseMessage detail = await scenario.Administrator.Session.GetAsync($"{scenario.MembersPath}/{deleter.AccountId}").ConfigureAwait(true);

        using JsonDocument blockProblem = await ProblemAssert.HoldsAsync(block, HttpStatusCode.NotFound, "membership.notFound").ConfigureAwait(true);
        using JsonDocument detailProblem = await ProblemAssert.HoldsAsync(detail, HttpStatusCode.NotFound, "membership.notFound").ConfigureAwait(true);
        Assert.Equal(AccountStatus.Deleted, (await PlatformAccountChangeSupport.ReadAsync(fixture, deleter.AccountId).ConfigureAwait(true)).Status);
        Assert.NotNull(api);
    }

    private static async Task MarkDeletedAsync(IntegrationFixture fixture)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Users.ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Status, AccountStatus.Deleted), TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<string> FailureAsync(ApiFactory api, Func<string, string> credentialFor)
    {
        using ApiSession session = new(api);
        string options = await SignInFlow.CreateOptionsAsync(session).ConfigureAwait(false);

        using HttpResponseMessage response = await SignInFlow.SignInAsync(session, credentialFor(options)).ConfigureAwait(false);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "signIn.failed").ConfigureAwait(false);

        Assert.Null(session.CookieValue(SignInFlow.SessionCookie));

        return await ProblemAssert.BodyWithoutTraceAsync(response).ConfigureAwait(false);
    }

    private static async Task<string> WrongProofBodyAsync(ApiFactory api, IntegrationFixture fixture, string email, string key)
    {
        fixture.Time.Advance(TimeSpan.FromSeconds(1));
        using ApiSession session = await RecoveryFlow.StartedAsync(api, email).ConfigureAwait(false);
        IReadOnlyList<Core.Features.Accounts.Recovery.AccountRecovery> recoveries = await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(false);
        await RecoveryFlow.IssueCodeAsync(fixture, "042917", recoveryId: recoveries[^1].Id).ConfigureAwait(false);

        using HttpResponseMessage response = await RecoveryFlow.ProofAsync(session, "042917", key).ConfigureAwait(false);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.proofInvalid").ConfigureAwait(false);

        return await ProblemAssert.BodyWithoutTraceAsync(response).ConfigureAwait(false);
    }
}