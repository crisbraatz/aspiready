using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Invitations.MemberInvitations.CancelMemberInvitation;

[Trait("Category", "Integration")]
public sealed class CancelMemberInvitationTests : IAsyncLifetime
{
    private const string Invitee = "invitee@example.test";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellingRevokesThePendingInvitationAndAuditsIt(bool expiredUnused)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededInvitation original = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee, validity: expiredUnused ? TimeSpan.FromHours(-1) : null).ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.RequestAsync(HttpMethod.Delete, $"{scenario.InvitationsPath}/{original.Invitation.Id}").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Invitation invitation = Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));

        Assert.Equal(InvitationState.Revoked, invitation.State);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AuditEntry entry = await platform.AuditEntries.AsNoTracking().SingleAsync(candidate => candidate.Action == AuditActions.InvitationRevoked, cancellationToken).ConfigureAwait(true);

            Assert.Equal(scenario.Administrator.AccountId, entry.ActorAccountId);
            Assert.Equal(original.Invitation.Id, entry.SubjectId);
            Assert.Equal(scenario.OrganizationId, entry.OrganizationId);
        }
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

        using HttpResponseMessage response = await scenario.Administrator.Session.RequestAsync(HttpMethod.Delete, $"{scenario.InvitationsPath}/{original.Invitation.Id}").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "invitation.notPending").ConfigureAwait(true);
        Assert.Equal(state, Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).State);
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
            using HttpResponseMessage response = await scenario.Administrator.Session.RequestAsync(HttpMethod.Delete, $"{scenario.InvitationsPath}/{invitationId}").ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "invitation.notFound").ConfigureAwait(true);
        }

        Assert.Equal(InvitationState.Pending, Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, other.Organization.Id).ConfigureAwait(true)).State);
        Assert.Equal(InvitationState.Pending, Assert.Single(await OrganizationSeed.InvitationsAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AMemberGets403AnOutsiderGets404AndNothingChanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount member = await scenario.SignInAsync("member@example.test").ConfigureAwait(true);
        using SeededAccount outsider = await scenario.SignInAsync("outsider@example.test", member: false).ConfigureAwait(true);
        SeededInvitation original = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee).ConfigureAwait(true);
        string path = $"{scenario.InvitationsPath}/{original.Invitation.Id}";

        using HttpResponseMessage asMember = await member.Session.RequestAsync(HttpMethod.Delete, path).ConfigureAwait(true);
        using HttpResponseMessage asOutsider = await outsider.Session.RequestAsync(HttpMethod.Delete, path).ConfigureAwait(true);

        using JsonDocument forbidden = await ProblemAssert.HoldsAsync(asMember, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument notFound = await ProblemAssert.HoldsAsync(asOutsider, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Equal(InvitationState.Pending, Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AnAnonymousRequestGets401AndAMissingAntiforgeryTokenGets400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using ApiSession anonymous = new(scenario.Api);
        string path = $"{scenario.InvitationsPath}/{Guid.CreateVersion7()}";

        using HttpResponseMessage unauthenticated = await anonymous.RequestAsync(HttpMethod.Delete, path).ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await scenario.Administrator.Session.RequestAsync(HttpMethod.Delete, path, withAntiforgery: false).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        using JsonDocument forgery = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }
}