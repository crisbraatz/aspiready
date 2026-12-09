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

namespace Aspiready.Tests.Features.Invitations.MemberInvitations.ResendMemberInvitation;

[Trait("Category", "Integration")]
public sealed class ResendMemberInvitationTests : IAsyncLifetime
{
    private const string Invitee = "invitee@example.test";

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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ResendingReplacesTheInvitationKeepingRoleAndLanguageAndKillsTheOldLink(bool expiredUnused)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededInvitation original = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee, MembershipRole.Administrator, validity: expiredUnused ? TimeSpan.FromHours(-1) : null, language: "es").ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage response = await scenario.Administrator.Session.PostAsync($"{scenario.InvitationsPath}/{original.Invitation.Id}/resend", body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Invitation[] invitations = await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);

        Assert.Equal([InvitationState.Revoked, InvitationState.Pending], invitations.Select(invitation => invitation.State));
        Assert.Equal(Invitee, invitations[1].Email);
        Assert.Equal(MembershipRole.Administrator, invitations[1].OrganizationRole);
        Assert.Equal("es", invitations[1].Language);
        Assert.Equal(InvitationKind.Member, invitations[1].Kind);
        Assert.Equal(fixture.Time.GetStorableUtcNow().AddHours(24), invitations[1].ExpiresAt);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the new invitation e-mail is delivered").ConfigureAwait(true);
        Assert.Contains("/es/invitation#token=", fixture.Emails.Delivered[0].TextBody, StringComparison.Ordinal);

        AuditEntry entry = await ReadSingleAuditAsync(fixture, AuditActions.InvitationResent, cancellationToken).ConfigureAwait(true);

        Assert.Equal(scenario.Administrator.AccountId, entry.ActorAccountId);
        Assert.Equal(invitations[1].Id, entry.SubjectId);
        Assert.Equal(scenario.OrganizationId, entry.OrganizationId);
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

        using HttpResponseMessage response = await scenario.Administrator.Session.PostAsync($"{scenario.InvitationsPath}/{original.Invitation.Id}/resend", body: null).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "invitation.notPending").ConfigureAwait(true);
        _ = Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Empty(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task AnUnknownOrForeignInvitationAnswers404InvitationNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededOrganization other = await OrganizationSeed.SeedAsync(fixture, "Other", "other@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededInvitation foreign = await MemberInvitationSeed.AddAsync(fixture, other.Organization.Id, Invitee).ConfigureAwait(true);

        foreach (Guid invitationId in new[] { Guid.CreateVersion7(), foreign.Invitation.Id, scenario.Organization.Invitation.Id })
        {
            using HttpResponseMessage response = await scenario.Administrator.Session.PostAsync($"{scenario.InvitationsPath}/{invitationId}/resend", body: null).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "invitation.notFound").ConfigureAwait(true);
        }

        Assert.Equal(InvitationState.Pending, Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, other.Organization.Id).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AMemberGets403AnOutsiderGets404AndNothingChanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount member = await scenario.SignInAsync("member@example.test").ConfigureAwait(true);
        using SeededAccount outsider = await scenario.SignInAsync("outsider@example.test", member: false).ConfigureAwait(true);
        SeededInvitation original = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee).ConfigureAwait(true);
        string path = $"{scenario.InvitationsPath}/{original.Invitation.Id}/resend";

        using HttpResponseMessage asMember = await member.Session.PostAsync(path, body: null).ConfigureAwait(true);
        using HttpResponseMessage asOutsider = await outsider.Session.PostAsync(path, body: null).ConfigureAwait(true);

        using JsonDocument forbidden = await ProblemAssert.HoldsAsync(asMember, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument notFound = await ProblemAssert.HoldsAsync(asOutsider, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        _ = Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAnonymousRequestGets401AndAMissingAntiforgeryTokenGets400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using ApiSession anonymous = new(scenario.Api);
        string path = $"{scenario.InvitationsPath}/{Guid.CreateVersion7()}/resend";

        using HttpResponseMessage unauthenticated = await anonymous.PostAsync(path, body: null).ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await scenario.Administrator.Session.PostAsync(path, body: null, withAntiforgery: false).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        using JsonDocument forgery = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }

    private static async Task<AuditEntry> ReadSingleAuditAsync(IntegrationFixture fixture, string action, CancellationToken cancellationToken)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == action, cancellationToken).ConfigureAwait(false);
        }
    }
}