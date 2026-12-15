using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Features.Organizations.Members;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Deletion.DeleteAccount;

[Trait("Category", "Integration")]
public sealed class DeleteAccountTests : IAsyncLifetime
{
    private const string Address = "Deleter.Person@example.test";

    public async ValueTask InitializeAsync()
    {
        await AccountDeletionFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task DeletingErasesTheAccountItsCredentialsAndStateAndLeavesAnAnonymousRecord()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount deleter = await scenario.SignInAsync(Address, MembershipRole.Administrator, name: "Dina Deleter").ConfigureAwait(true);
        using SeededAccount bystander = await scenario.SignInAsync("bystander@example.test", name: "Bruno Bystander").ConfigureAwait(true);
        await AccountDeletionFlow.SeedCredentialsAsync(fixture, api, deleter.AccountId).ConfigureAwait(true);
        await AccountDeletionFlow.SeedCredentialsAsync(fixture, api, bystander.AccountId).ConfigureAwait(true);
        Guid photoObjectId = await AccountPhotoSeed.SetAsync(fixture, deleter.AccountId).ConfigureAwait(true);
        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"AspNetUsers\" SET \"RecoveryKeyHash\" = 'hash', \"PhoneNumber\" = '+5511999999999' WHERE \"Id\" = '{deleter.AccountId}'", TestContext.Current.CancellationToken).ConfigureAwait(true);
        Guid beta = await SeedOrganizationAsync(fixture, scenario, "Beta", "bob@example.test", "Bob Beta", MembershipRole.Administrator, deleter.AccountId, MembershipStatus.Active).ConfigureAwait(true);
        Guid delta = await SeedOrganizationAsync(fixture, scenario, "Delta", "dora@example.test", "Dora Delta", MembershipRole.Administrator, deleter.AccountId, MembershipStatus.Blocked).ConfigureAwait(true);
        Guid gamma = await SeedOrganizationAsync(fixture, scenario, "Gamma", "gina@example.test", "Gina Gamma", MembershipRole.Administrator, deleter.AccountId, MembershipStatus.Removed).ConfigureAwait(true);
        string stampBefore = (await AccountDeletionFlow.AccountAsync(fixture, deleter.AccountId).ConfigureAwait(true)).SecurityStamp!;
        DateTimeOffset removedBefore = (await MembershipChangeSupport.ReadAsync(fixture, gamma, deleter.AccountId).ConfigureAwait(true)).RemovedAt!.Value;
        fixture.Time.Advance(TimeSpan.FromMinutes(7));

        using HttpResponseMessage response = await AccountDeletionFlow.DeleteAsync(fixture, deleter, Address.ToUpperInvariant()).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await AssertAnonymousTombstoneAsync(fixture, deleter.AccountId, stampBefore).ConfigureAwait(true);
        Assert.All(await StateCountsAsync(fixture, deleter.AccountId).ConfigureAwait(true), count => Assert.Equal(0, count));
        Assert.All(await StateCountsAsync(fixture, bystander.AccountId).ConfigureAwait(true), count => Assert.True(count > 0));

        foreach (Guid organizationId in new[] { scenario.OrganizationId, beta, delta })
        {
            Membership membership = await MembershipChangeSupport.ReadAsync(fixture, organizationId, deleter.AccountId).ConfigureAwait(true);

            Assert.Equal(MembershipStatus.Removed, membership.Status);
            Assert.Equal(fixture.Time.GetStorableUtcNow(), membership.RemovedAt);
            Assert.Null(membership.BlockedAt);
        }

        Assert.Equal(removedBefore, (await MembershipChangeSupport.ReadAsync(fixture, gamma, deleter.AccountId).ConfigureAwait(true)).RemovedAt);
        Assert.Equal(MembershipStatus.Active, (await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, bystander.AccountId).ConfigureAwait(true)).Status);

        await AccountDeletionFlow.AssertQueuedAsync(fixture, MessagingHostingExtensions.AccountDeletionEmailQueue, 1).ConfigureAwait(true);
        await AccountDeletionFlow.AssertQueuedAsync(fixture, MessagingHostingExtensions.MembershipNotificationEmailQueue, 3).ConfigureAwait(true);
        await AccountDeletionFlow.AssertQueuedAsync(fixture, MessagingHostingExtensions.ObjectStorageCleanupQueue, 1).ConfigureAwait(true);
        Assert.NotEqual(Guid.Empty, photoObjectId);
    }

    [Fact]
    public async Task TheAuditHoldsIdsOnlyAndNothingLogsTheAddressOrTheName()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount deleter = await scenario.SignInAsync(Address, MembershipRole.Administrator, name: "Dina Deleter").ConfigureAwait(true);

        using HttpResponseMessage response = await AccountDeletionFlow.DeleteAsync(fixture, deleter, Address).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AuditEntry deleted = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.AccountDeleted, TestContext.Current.CancellationToken).ConfigureAwait(true);
            AuditEntry removed = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.MembershipRemoved && entry.SubjectId == deleter.AccountId, TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(deleter.AccountId, deleted.ActorAccountId);
            Assert.Equal(deleter.AccountId, deleted.SubjectId);
            Assert.Equal(deleter.AccountId, removed.ActorAccountId);
            Assert.Equal(scenario.OrganizationId, removed.OrganizationId);

            string dump = JsonSerializer.Serialize(await platform.AuditEntries.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

            Assert.DoesNotContain("example.test", dump, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Dina", dump, StringComparison.Ordinal);
        }

        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains("example.test", StringComparison.OrdinalIgnoreCase) || message.Contains("Dina", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheResponseClearsTheSessionCookieAndTheOldCookieNoLongerAuthenticates()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount deleter = await scenario.SignInAsync(Address, MembershipRole.Administrator).ConfigureAwait(true);
        string token = deleter.Session.CookieValue(SignInFlow.SessionCookie)!;

        using HttpResponseMessage response = await AccountDeletionFlow.DeleteAsync(fixture, deleter, Address).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(deleter.Session.LastSetCookies, cookie => cookie.StartsWith($"{SignInFlow.SessionCookie}=;", StringComparison.Ordinal) && cookie.Contains("expires=", StringComparison.OrdinalIgnoreCase));

        using ApiSession replay = new(await fixture.GetApiAsync().ConfigureAwait(true));
        replay.AddCookie(SignInFlow.SessionCookie, token);
        await replay.RefreshAntiforgeryAsync().ConfigureAwait(true);
        using HttpResponseMessage profile = await replay.GetAsync("/api/account/profile").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(profile, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Theory]
    [InlineData("someone.else@example.test")]
    [InlineData("")]
    [InlineData(null)]
    public async Task ATypedAddressThatDoesNotMatchAnswers400AndChangesNothingAndKeepsTheGrant(string? typed)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount deleter = await scenario.SignInAsync(Address, MembershipRole.Administrator).ConfigureAwait(true);
        Guid grantId = await AccountDeletionFlow.GrantAsync(fixture, deleter.AccountId).ConfigureAwait(true);

        using HttpResponseMessage response = await AccountDeletionFlow.DeleteAsync(fixture, deleter, typed, grantId).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "account.deletion.emailMismatch").ConfigureAwait(true);
        Assert.Equal("account.deletion.emailMismatch", Assert.Single(problem.RootElement.GetProperty("errors").GetProperty("email").EnumerateArray()).GetString());
        await AssertUntouchedAsync(fixture, deleter.AccountId, grantId).ConfigureAwait(true);
    }

    [Fact]
    public async Task ASoleAdministratorGetsAConflictListingTheBlockersAndNothingChanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        Guid grantId = await AccountDeletionFlow.GrantAsync(fixture, scenario.Administrator.AccountId).ConfigureAwait(true);

        using HttpResponseMessage response = await AccountDeletionFlow.DeleteAsync(fixture, scenario.Administrator, "administrator@example.test", grantId).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "account.deletion.blocked").ConfigureAwait(true);
        JsonElement blocker = Assert.Single(problem.RootElement.GetProperty("blockers").EnumerateArray());
        Assert.Equal("organizationAdministrator", blocker.GetProperty("kind").GetString());
        Assert.Equal(scenario.OrganizationId, blocker.GetProperty("organizationId").GetGuid());
        Assert.Equal("Acme", blocker.GetProperty("organizationName").GetString());
        Assert.Equal("active", blocker.GetProperty("organizationStatus").GetString());
        await AssertUntouchedAsync(fixture, scenario.Administrator.AccountId, grantId).ConfigureAwait(true);
        Assert.NotNull(api);
    }

    [Fact]
    public async Task TheSolePlatformAdministratorGetsAConflict()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, Address).ConfigureAwait(true);
        Guid grantId = await AccountDeletionFlow.GrantAsync(fixture, administrator.AccountId).ConfigureAwait(true);

        using HttpResponseMessage response = await AccountDeletionFlow.DeleteAsync(fixture, administrator, Address, grantId).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "account.deletion.blocked").ConfigureAwait(true);
        Assert.Equal("platformAdministrator", Assert.Single(problem.RootElement.GetProperty("blockers").EnumerateArray()).GetProperty("kind").GetString());
        await AssertUntouchedAsync(fixture, administrator.AccountId, grantId).ConfigureAwait(true);
    }

    [Fact]
    public async Task APlatformAdministratorWithAnotherActiveOneIsDeletedAndLosesTheRole()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, Address).ConfigureAwait(true);
        _ = await PlatformAccountSeed.AddAsync(fixture, api, "other-platform@example.test", "Otto Other", platformAdministrator: true).ConfigureAwait(true);

        using HttpResponseMessage response = await AccountDeletionFlow.DeleteAsync(fixture, administrator, Address).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(1, await platform.PlatformAdministrators.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.False(await platform.PlatformAdministrators.AnyAsync(row => row.AccountId == administrator.AccountId, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task AMissingGrantAnswers403GrantRequiredAndChangesNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount deleter = await scenario.SignInAsync(Address, MembershipRole.Administrator).ConfigureAwait(true);

        using HttpResponseMessage response = await deleter.Session.RequestAsync(HttpMethod.Delete, AccountDeletionFlow.Path, new { email = Address }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "grant.required").ConfigureAwait(true);
        Assert.Equal(AccountStatus.Active, (await AccountDeletionFlow.AccountAsync(fixture, deleter.AccountId).ConfigureAwait(true)).Status);
    }

    [Fact]
    public async Task AGrantForAnotherActionOfAnotherAccountExpiredOrAlreadyUsedAnswers403GrantInvalid()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount deleter = await scenario.SignInAsync(Address, MembershipRole.Administrator).ConfigureAwait(true);
        Guid otherAction = await GrantFlow.SeedGrantedAsync(fixture, deleter.AccountId, SensitiveOperations.EmailChange, deleter.AccountId.ToString()).ConfigureAwait(true);
        Guid otherAccount = await GrantFlow.SeedGrantedAsync(fixture, scenario.Administrator.AccountId, SensitiveOperations.AccountDelete, scenario.Administrator.AccountId.ToString()).ConfigureAwait(true);
        Guid used = await AccountDeletionFlow.GrantAsync(fixture, deleter.AccountId).ConfigureAwait(true);
        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"SensitiveOperationGrants\" SET \"State\" = '{nameof(GrantState.Consumed)}' WHERE \"Id\" = '{used}'", TestContext.Current.CancellationToken).ConfigureAwait(true);
        Guid expired = await AccountDeletionFlow.GrantAsync(fixture, deleter.AccountId).ConfigureAwait(true);
        fixture.Time.Advance(SensitiveOperationGrant.Lifetime + TimeSpan.FromSeconds(1));

        foreach (Guid grantId in new[] { otherAction, otherAccount, used, expired, Guid.CreateVersion7() })
        {
            using HttpResponseMessage response = await AccountDeletionFlow.DeleteAsync(fixture, deleter, Address, grantId).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        }

        Assert.Equal(AccountStatus.Active, (await AccountDeletionFlow.AccountAsync(fixture, deleter.AccountId).ConfigureAwait(true)).Status);
        await AccountDeletionFlow.AssertNothingQueuedAsync(fixture).ConfigureAwait(true);
    }

    [Fact]
    public async Task RefusedRequestsQueueNoMessage()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);

        using HttpResponseMessage mismatch = await AccountDeletionFlow.DeleteAsync(fixture, scenario.Administrator, "wrong@example.test").ConfigureAwait(true);
        using HttpResponseMessage blocked = await AccountDeletionFlow.DeleteAsync(fixture, scenario.Administrator, "administrator@example.test").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        await AccountDeletionFlow.AssertNothingQueuedAsync(fixture).ConfigureAwait(true);
    }

    [Fact]
    public async Task WithoutASessionOrAnAntiforgeryTokenTheRequestIsRefused()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount deleter = await scenario.SignInAsync(Address, MembershipRole.Administrator).ConfigureAwait(true);
        using ApiSession anonymous = new(api);
        await anonymous.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage unauthenticated = await anonymous.RequestAsync(HttpMethod.Delete, AccountDeletionFlow.Path, new { grantId = Guid.CreateVersion7(), email = Address }).ConfigureAwait(true);
        using HttpResponseMessage forged = await deleter.Session.RequestAsync(HttpMethod.Delete, AccountDeletionFlow.Path, new { grantId = Guid.CreateVersion7(), email = Address }, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(unauthenticated, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(forged, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Equal(AccountStatus.Active, (await AccountDeletionFlow.AccountAsync(fixture, deleter.AccountId).ConfigureAwait(true)).Status);
    }

    [Fact]
    public async Task TheFreedAddressCanBeUsedByANewAccountAndTheTombstoneNeverMatches()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount deleter = await scenario.SignInAsync(Address, MembershipRole.Administrator).ConfigureAwait(true);
        using HttpResponseMessage response = await AccountDeletionFlow.DeleteAsync(fixture, deleter, Address).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Guid reborn = await PlatformScope.CreateAccountAsync(api.Services, Address, "Dina Again").ConfigureAwait(true);

        Assert.NotEqual(deleter.AccountId, reborn);
        Assert.Equal(AccountStatus.Deleted, (await AccountDeletionFlow.AccountAsync(fixture, deleter.AccountId).ConfigureAwait(true)).Status);
        Assert.Equal(Address, (await AccountDeletionFlow.AccountAsync(fixture, reborn).ConfigureAwait(true)).Email);
    }

    [Fact]
    public async Task AnAcceptedInvitationOfTheAccountLosesTheAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount deleter = await scenario.SignInAsync(Address, MembershipRole.Administrator).ConfigureAwait(true);
        SeededInvitation accepted = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Address, state: InvitationState.Accepted).ConfigureAwait(true);
        SeededInvitation pending = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "someone-else@example.test").ConfigureAwait(true);
        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"Invitations\" SET \"AcceptedByAccountId\" = '{deleter.AccountId}' WHERE \"Id\" = '{accepted.Invitation.Id}'", TestContext.Current.CancellationToken).ConfigureAwait(true);

        using HttpResponseMessage response = await AccountDeletionFlow.DeleteAsync(fixture, deleter, Address).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Invitation[] invitations = await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
        Assert.Equal(string.Empty, invitations.Single(invitation => invitation.Id == accepted.Invitation.Id).Email);
        Assert.Equal("someone-else@example.test", invitations.Single(invitation => invitation.Id == pending.Invitation.Id).Email);
    }

    private static async Task AssertAnonymousTombstoneAsync(IntegrationFixture fixture, Guid accountId, string stampBefore)
    {
        Account stored = await AccountDeletionFlow.AccountAsync(fixture, accountId).ConfigureAwait(false);

        Assert.Equal(AccountStatus.Deleted, stored.Status);
        Assert.Equal(fixture.Time.GetStorableUtcNow(), stored.DeletedAt);
        Assert.Equal(string.Empty, stored.Name);
        Assert.Null(stored.Email);
        Assert.Null(stored.NormalizedEmail);
        Assert.Null(stored.UserName);
        Assert.Null(stored.NormalizedUserName);
        Assert.Null(stored.PhoneNumber);
        Assert.Null(stored.RecoveryKeyHash);
        Assert.Null(stored.PhotoObjectId);
        Assert.Null(stored.PhotoContentType);
        Assert.Null(stored.LastAccessAt);
        Assert.False(stored.EmailConfirmed);
        Assert.False(stored.TwoFactorEnabled);
        Assert.NotEqual(stampBefore, stored.SecurityStamp, StringComparer.Ordinal);
    }

    private static async Task<Guid> SeedOrganizationAsync(IntegrationFixture fixture, MemberScenario scenario, string name, string administratorEmail, string administratorName, MembershipRole role, Guid memberId, MembershipStatus memberStatus)
    {
        SeededOrganization organization = await OrganizationSeed.SeedAsync(fixture, name, $"owner-{name.ToUpperInvariant()}@example.test", status: OrganizationStatus.Active).ConfigureAwait(false);

        _ = await OrganizationMembershipSeed.AddMemberAsync(fixture, scenario.Api, administratorEmail, administratorName, organization.Organization.Id, role).ConfigureAwait(false);
        await OrganizationMembershipSeed.AddAsync(fixture, memberId, organization.Organization.Id, MembershipRole.Member, memberStatus).ConfigureAwait(false);

        return organization.Organization.Id;
    }

    private static async Task AssertUntouchedAsync(IntegrationFixture fixture, Guid accountId, Guid grantId)
    {
        Account account = await AccountDeletionFlow.AccountAsync(fixture, accountId).ConfigureAwait(false);

        Assert.Equal(AccountStatus.Active, account.Status);
        Assert.NotNull(account.Email);
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(false)).State);
        await AccountDeletionFlow.AssertNothingQueuedAsync(fixture).ConfigureAwait(false);
    }

    private static async Task<int[]> StateCountsAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            string challenge = $"challenge-{accountId:N}";

            return
            [
                await platform.UserPasskeys.CountAsync(row => row.UserId == accountId, cancellationToken).ConfigureAwait(false),
                await platform.UserTokens.CountAsync(row => row.UserId == accountId, cancellationToken).ConfigureAwait(false),
                await platform.DeviceSessions.CountAsync(row => row.AccountId == accountId, cancellationToken).ConfigureAwait(false),
                await platform.SignInChallenges.CountAsync(row => row.AccountId == accountId, cancellationToken).ConfigureAwait(false),
                await platform.SensitiveOperationGrants.CountAsync(row => row.AccountId == accountId, cancellationToken).ConfigureAwait(false),
                await platform.PasskeyChallenges.CountAsync(row => row.ChallengeHash == challenge, cancellationToken).ConfigureAwait(false),
                await platform.AccountRecoveries.CountAsync(row => row.AccountId == accountId, cancellationToken).ConfigureAwait(false),
                await platform.AccountEmailChanges.CountAsync(row => row.AccountId == accountId, cancellationToken).ConfigureAwait(false),
                await platform.TotpCodeUses.CountAsync(row => row.AccountId == accountId, cancellationToken).ConfigureAwait(false),
            ];
        }
    }
}