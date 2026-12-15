using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Invitations.Acceptance.AcceptInvitation;

[Trait("Category", "Integration")]
public sealed class AcceptMemberInvitationTests : IAsyncLifetime
{
    private const string Invitee = "invitee@example.test";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData(MembershipRole.Member)]
    [InlineData(MembershipRole.Administrator)]
    public async Task ANewPersonJoinsWithTheRoleOfTheInvitationAndNoPlatformGrants(MembershipRole role)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization organization = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededInvitation seeded = await MemberInvitationSeed.AddAsync(fixture, organization.Organization.Id, Invitee, role).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api, clientAddress: "203.0.113.92");
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, "Ines Invitee").ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, "Ines Invitee", authenticator.Create(options)).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(organization.Organization.Id, body.RootElement.GetProperty("organizationId").GetGuid());

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Membership membership = await platform.Memberships.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);
            Invitation invitation = await platform.Invitations.AsNoTracking().SingleAsync(candidate => candidate.Kind == InvitationKind.Member, cancellationToken).ConfigureAwait(true);

            Assert.Equal(role, membership.Role);
            Assert.Equal(MembershipStatus.Active, membership.Status);
            Assert.Equal(membership.CreatedAt, membership.JoinedAt);
            Assert.Equal(InvitationState.Accepted, invitation.State);
            Assert.Equal(membership.AccountId, invitation.AcceptedByAccountId);
            Assert.Empty(await platform.PlatformAdministrators.ToListAsync(cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task AnInvitationToTheAddressOfADeletedAccountCreatesAFreshAccount()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount former = await scenario.SignInAsync(Invitee).ConfigureAwait(true);
        using HttpResponseMessage deleted = await AccountDeletionFlow.DeleteAsync(fixture, former, Invitee).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        SeededInvitation seeded = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee).ConfigureAwait(true);
        using ApiSession session = new(scenario.Api, clientAddress: "203.0.113.94");
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, "Ines Again").ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, "Ines Again", authenticator.Create(options)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account fresh = await platform.Users.AsNoTracking().SingleAsync(account => account.Email == Invitee, cancellationToken).ConfigureAwait(true);
            Account tombstone = await platform.Users.AsNoTracking().SingleAsync(account => account.Id == former.AccountId, cancellationToken).ConfigureAwait(true);
            Membership membership = await platform.Memberships.AsNoTracking().SingleAsync(candidate => candidate.AccountId == fresh.Id, cancellationToken).ConfigureAwait(true);
            Membership old = await platform.Memberships.AsNoTracking().SingleAsync(candidate => candidate.AccountId == former.AccountId, cancellationToken).ConfigureAwait(true);

            Assert.NotEqual(former.AccountId, fresh.Id);
            Assert.Equal(AccountStatus.Active, fresh.Status);
            Assert.Equal("Ines Again", fresh.Name);
            Assert.Equal(AccountStatus.Deleted, tombstone.Status);
            Assert.Equal(MembershipStatus.Active, membership.Status);
            Assert.Equal(MembershipStatus.Removed, old.Status);
        }
    }

    [Fact]
    public async Task AnAddressThatAlreadyHasAnAccountCannotCreateAnotherOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization organization = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededInvitation seeded = await MemberInvitationSeed.AddAsync(fixture, organization.Organization.Id, Invitee).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount existing = await PlatformAdministratorSeed.SignedInAsync(fixture, api, Invitee, platformAdministrator: false).ConfigureAwait(true);
        using ApiSession session = new(api, clientAddress: "203.0.113.93");
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, "Ines Invitee").ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, "Ines Invitee", authenticator.Create(options)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
        Assert.Equal(InvitationState.Pending, Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, organization.Organization.Id).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AnOrganizationThatIsNoLongerActiveMakesTheInvitationInvalid()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization organization = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Suspended).ConfigureAwait(true);
        SeededInvitation seeded = await MemberInvitationSeed.AddAsync(fixture, organization.Organization.Id, Invitee).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api, clientAddress: "203.0.113.94");

        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(exchange, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task TheSummaryTellsTheKindTheRoleTheOrganizationAndWhetherTheAccountExists()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization organization = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededInvitation seeded = await MemberInvitationSeed.AddAsync(fixture, organization.Organization.Id, Invitee, MembershipRole.Administrator).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession first = new(api);
        using HttpResponseMessage before = await InvitationFlow.ExchangeAsync(first, seeded.Token).ConfigureAwait(true);
        using JsonDocument newPerson = JsonDocument.Parse(await before.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
        using SeededAccount existing = await PlatformAdministratorSeed.SignedInAsync(fixture, api, Invitee, platformAdministrator: false).ConfigureAwait(true);
        using ApiSession second = new(api);
        using HttpResponseMessage after = await InvitationFlow.ExchangeAsync(second, seeded.Token).ConfigureAwait(true);
        using JsonDocument knownPerson = JsonDocument.Parse(await after.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
        using HttpResponseMessage current = await second.GetAsync("/api/invitations/current").ConfigureAwait(true);
        using JsonDocument currentBody = JsonDocument.Parse(await current.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));

        Assert.Equal("member", newPerson.RootElement.GetProperty("kind").GetString());
        Assert.Equal("administrator", newPerson.RootElement.GetProperty("organizationRole").GetString());
        Assert.Equal("Acme", newPerson.RootElement.GetProperty("organizationName").GetString());
        Assert.False(newPerson.RootElement.GetProperty("accountExists").GetBoolean());
        Assert.True(knownPerson.RootElement.GetProperty("accountExists").GetBoolean());
        Assert.Equal("member", currentBody.RootElement.GetProperty("kind").GetString());
        Assert.Equal("administrator", currentBody.RootElement.GetProperty("organizationRole").GetString());
    }

    [Fact]
    public async Task AnExistingAccountJoinsWithTheRoleOfTheInvitationAndAuditsIt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization organization = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededInvitation seeded = await MemberInvitationSeed.AddAsync(fixture, organization.Organization.Id, Invitee, MembershipRole.Member).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, Invitee, platformAdministrator: false).ConfigureAwait(true);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(account.Session, seeded.Token).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.PostAsync("/api/invitations/current/membership", body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Membership membership = await platform.Memberships.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);
            List<string> actions = await platform.AuditEntries.AsNoTracking().Select(entry => entry.Action).ToListAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(MembershipRole.Member, membership.Role);
            Assert.Equal(MembershipStatus.Active, membership.Status);
            Assert.Equal(InvitationState.Accepted, (await platform.Invitations.AsNoTracking().SingleAsync(candidate => candidate.Kind == InvitationKind.Member, cancellationToken).ConfigureAwait(true)).State);
            Assert.Contains(AuditActions.MembershipGranted, actions, StringComparer.Ordinal);
        }
    }

    [Theory]
    [InlineData(MembershipStatus.Active)]
    [InlineData(MembershipStatus.Blocked)]
    public async Task AnActiveOrBlockedMemberGets409AndTheInvitationStaysPending(MembershipStatus status)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization organization = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededInvitation seeded = await MemberInvitationSeed.AddAsync(fixture, organization.Organization.Id, Invitee, MembershipRole.Administrator).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await OrganizationMembershipSeed.SignedInAsync(fixture, api, Invitee, organization.Organization.Id, MembershipRole.Member, platformAdministrator: false, status).ConfigureAwait(true);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(account.Session, seeded.Token).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.PostAsync("/api/invitations/current/membership", body: null).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "membership.alreadyMember").ConfigureAwait(true);
        Assert.Equal(InvitationState.Pending, Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, organization.Organization.Id).ConfigureAwait(true)).State);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Membership membership = await platform.Memberships.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(MembershipRole.Member, membership.Role);
            Assert.Equal(status, membership.Status);
        }
    }

    [Fact]
    public async Task ARemovedMemberIsRestoredWithTheNewRoleAndKeepsTheOriginalCreationDate()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization organization = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededInvitation seeded = await MemberInvitationSeed.AddAsync(fixture, organization.Organization.Id, Invitee, MembershipRole.Administrator).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await OrganizationMembershipSeed.SignedInAsync(fixture, api, Invitee, organization.Organization.Id, MembershipRole.Member, platformAdministrator: false, MembershipStatus.Removed).ConfigureAwait(true);
        DateTimeOffset createdAt = await ReadCreatedAtAsync(fixture, account.AccountId).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromHours(1));
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(account.Session, seeded.Token).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.PostAsync("/api/invitations/current/membership", body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Membership membership = await platform.Memberships.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);
            List<string> actions = await platform.AuditEntries.AsNoTracking().Select(entry => entry.Action).ToListAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(MembershipRole.Administrator, membership.Role);
            Assert.Equal(MembershipStatus.Active, membership.Status);
            Assert.Equal(createdAt, membership.CreatedAt);
            Assert.True(membership.JoinedAt > createdAt);
            Assert.Null(membership.BlockedAt);
            Assert.Null(membership.RemovedAt);
            Assert.Contains(AuditActions.MembershipRestored, actions, StringComparer.Ordinal);
        }
    }

    [Fact]
    public async Task AnotherAccountIsRefusedWithoutRevealingTheInvitedAddress()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization organization = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededInvitation seeded = await MemberInvitationSeed.AddAsync(fixture, organization.Organization.Id, Invitee).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "other@example.test", platformAdministrator: false).ConfigureAwait(true);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(other.Session, seeded.Token).ConfigureAwait(true);

        using HttpResponseMessage response = await other.Session.PostAsync("/api/invitations/current/membership", body: null).ConfigureAwait(true);

        string raw = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "invitation.wrongAccount").ConfigureAwait(true);
        Assert.DoesNotContain(Invitee, raw, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(InvitationState.Pending, Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, organization.Organization.Id).ConfigureAwait(true)).State);
    }

    private static async Task<DateTimeOffset> ReadCreatedAtAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Memberships
                .AsNoTracking()
                .Where(membership => membership.AccountId == accountId)
                .Select(membership => membership.CreatedAt)
                .SingleAsync(TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }
}