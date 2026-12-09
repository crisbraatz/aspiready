using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Invitations.MemberInvitations.ChangeMemberInvitationRecipient;

[Trait("Category", "Integration")]
public sealed class ChangeMemberInvitationRecipientTests : IAsyncLifetime
{
    private const string Invitee = "invitee@example.test";

    private const string Replacement = "replacement@example.test";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ChangingTheAddressReplacesTheInvitationKeepingTheRoleAndSendsToTheNewAddress()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededInvitation original = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee, MembershipRole.Administrator, language: "pt-BR").ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage response = await scenario.Administrator.Session.RequestAsync(HttpMethod.Put, $"{scenario.InvitationsPath}/{original.Invitation.Id}", new { email = Replacement }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Invitation[] invitations = await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);

        Assert.Equal([InvitationState.Revoked, InvitationState.Pending], invitations.Select(invitation => invitation.State));
        Assert.Equal(Replacement, invitations[1].Email);
        Assert.Equal(Replacement.ToUpperInvariant(), invitations[1].NormalizedEmail);
        Assert.Equal(MembershipRole.Administrator, invitations[1].OrganizationRole);
        Assert.Equal("pt-BR", invitations[1].Language);
        Assert.Equal(fixture.Time.GetStorableUtcNow().AddHours(24), invitations[1].ExpiresAt);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the invitation e-mail is delivered").ConfigureAwait(true);
        Assert.Equal(Replacement, fixture.Emails.Delivered[0].RecipientAddress);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AuditEntry entry = await platform.AuditEntries.AsNoTracking().SingleAsync(candidate => candidate.Action == AuditActions.InvitationRecipientChanged, cancellationToken).ConfigureAwait(true);

            Assert.Equal(scenario.Administrator.AccountId, entry.ActorAccountId);
            Assert.Equal(invitations[1].Id, entry.SubjectId);
        }
    }

    [Fact]
    public async Task TheSameAddressIsAcceptedAndBehavesLikeAResend()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededInvitation original = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));

        using HttpResponseMessage response = await scenario.Administrator.Session.RequestAsync(HttpMethod.Put, $"{scenario.InvitationsPath}/{original.Invitation.Id}", new { email = Invitee }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([InvitationState.Revoked, InvitationState.Pending], (await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).Select(invitation => invitation.State));
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the invitation e-mail is delivered").ConfigureAwait(true);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("a@example.test, b@example.test")]
    public async Task AnInvalidAddressAnswers400OnTheEmailField(string email)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededInvitation original = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee).ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.RequestAsync(HttpMethod.Put, $"{scenario.InvitationsPath}/{original.Invitation.Id}", new { email }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.email.format").ConfigureAwait(true);
        Assert.Equal("invitation.email.format", problem.RootElement.GetProperty("errors").GetProperty("email")[0].GetString());
        Assert.Equal(InvitationState.Pending, Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AnAddressWithAnotherPendingInvitationAnswers409AndChangesNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededInvitation original = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee).ConfigureAwait(true);
        _ = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Replacement).ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.RequestAsync(HttpMethod.Put, $"{scenario.InvitationsPath}/{original.Invitation.Id}", new { email = Replacement.ToUpperInvariant() }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "invitation.alreadyPending").ConfigureAwait(true);
        Invitation[] invitations = await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);

        Assert.Equal(2, invitations.Length);
        Assert.All(invitations, invitation => Assert.Equal(InvitationState.Pending, invitation.State));
    }

    [Theory]
    [InlineData(MembershipStatus.Active)]
    [InlineData(MembershipStatus.Blocked)]
    public async Task AnAddressOfAMemberAnswers409AlreadyMember(MembershipStatus status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededInvitation original = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee).ConfigureAwait(true);
        _ = await scenario.AddMemberAsync(Replacement, "Existing Person", status: status).ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.RequestAsync(HttpMethod.Put, $"{scenario.InvitationsPath}/{original.Invitation.Id}", new { email = Replacement }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "membership.alreadyMember").ConfigureAwait(true);
        Assert.Equal(InvitationState.Pending, Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AnExpiredPendingRowOnTheNewAddressIsMarkedExpiredAndReplaced()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededInvitation lapsed = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Replacement, validity: TimeSpan.FromHours(-1)).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        SeededInvitation original = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));

        using HttpResponseMessage response = await scenario.Administrator.Session.RequestAsync(HttpMethod.Put, $"{scenario.InvitationsPath}/{original.Invitation.Id}", new { email = Replacement }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Invitation[] invitations = await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);

        Assert.Equal(InvitationState.Expired, invitations.Single(invitation => invitation.Id == lapsed.Invitation.Id).State);
        Assert.Equal(InvitationState.Revoked, invitations.Single(invitation => invitation.Id == original.Invitation.Id).State);
        _ = Assert.Single(invitations, invitation => invitation.State == InvitationState.Pending);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the invitation e-mail is delivered").ConfigureAwait(true);
    }

    [Theory]
    [InlineData(InvitationState.Accepted)]
    [InlineData(InvitationState.Revoked)]
    [InlineData(InvitationState.Expired)]
    public async Task AnInvitationThatIsNoLongerPendingAnswers409(InvitationState state)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededInvitation original = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee, state: state).ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.RequestAsync(HttpMethod.Put, $"{scenario.InvitationsPath}/{original.Invitation.Id}", new { email = Replacement }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "invitation.notPending").ConfigureAwait(true);
        _ = Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task UnknownForeignAndResponsiblePersonInvitationsAreNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededOrganization other = await OrganizationSeed.SeedAsync(fixture, "Other", "other@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededInvitation foreign = await MemberInvitationSeed.AddAsync(fixture, other.Organization.Id, Invitee).ConfigureAwait(true);

        foreach (Guid invitationId in new[] { Guid.CreateVersion7(), foreign.Invitation.Id, scenario.Organization.Invitation.Id })
        {
            using HttpResponseMessage response = await scenario.Administrator.Session.RequestAsync(HttpMethod.Put, $"{scenario.InvitationsPath}/{invitationId}", new { email = Replacement }).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "invitation.notFound").ConfigureAwait(true);
        }

        Assert.Equal(InvitationState.Pending, Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, other.Organization.Id).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AMemberGets403AnOutsiderGets404AndAnAnonymousRequestGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount member = await scenario.SignInAsync("member@example.test").ConfigureAwait(true);
        using SeededAccount outsider = await scenario.SignInAsync("outsider@example.test", member: false).ConfigureAwait(true);
        using ApiSession anonymous = new(scenario.Api);
        SeededInvitation original = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee).ConfigureAwait(true);
        string path = $"{scenario.InvitationsPath}/{original.Invitation.Id}";

        using HttpResponseMessage asMember = await member.Session.RequestAsync(HttpMethod.Put, path, new { email = Replacement }).ConfigureAwait(true);
        using HttpResponseMessage asOutsider = await outsider.Session.RequestAsync(HttpMethod.Put, path, new { email = Replacement }).ConfigureAwait(true);
        using HttpResponseMessage unauthenticated = await anonymous.RequestAsync(HttpMethod.Put, path, new { email = Replacement }).ConfigureAwait(true);

        using JsonDocument forbidden = await ProblemAssert.HoldsAsync(asMember, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument notFound = await ProblemAssert.HoldsAsync(asOutsider, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Equal(InvitationState.Pending, Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).State);
    }
}