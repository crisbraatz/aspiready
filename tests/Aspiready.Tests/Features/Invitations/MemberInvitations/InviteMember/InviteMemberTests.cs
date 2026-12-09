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

namespace Aspiready.Tests.Features.Invitations.MemberInvitations.InviteMember;

[Trait("Category", "Integration")]
public sealed class InviteMemberTests : IAsyncLifetime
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
    [InlineData("administrator", MembershipRole.Administrator)]
    [InlineData("member", MembershipRole.Member)]
    public async Task AnAdministratorInvitesWithARoleAndTheLinkIsEmailedInTheirLanguage(string role, MembershipRole expected)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.PostAsync(scenario.InvitationsPath, new { email = Invitee, role, language = "pt-BR" }).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Invitation invitation = Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(invitation.Id, body.RootElement.GetProperty("invitationId").GetGuid());
        Assert.Equal(InvitationKind.Member, invitation.Kind);
        Assert.Equal(expected, invitation.OrganizationRole);
        Assert.Equal(InvitationState.Pending, invitation.State);
        Assert.False(invitation.GrantsPlatformAdministrator);
        Assert.Equal("pt-BR", invitation.Language);
        Assert.Equal(Invitee, invitation.Email);
        Assert.Equal(fixture.Time.GetStorableUtcNow().AddHours(24), invitation.ExpiresAt);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the invitation e-mail is delivered").ConfigureAwait(true);
        Assert.Equal(Invitee, fixture.Emails.Delivered[0].RecipientAddress);
        Assert.Contains("/pt-BR/invitation#token=", fixture.Emails.Delivered[0].TextBody, StringComparison.Ordinal);
        Assert.Contains("Acme", fixture.Emails.Delivered[0].TextBody, StringComparison.Ordinal);

        AuditEntry entry = await ReadSingleAuditAsync(fixture, AuditActions.MemberInvited, cancellationToken).ConfigureAwait(true);

        Assert.Equal(scenario.Administrator.AccountId, entry.ActorAccountId);
        Assert.Equal(scenario.OrganizationId, entry.OrganizationId);
        Assert.Equal(invitation.Id, entry.SubjectId);
        Assert.False(string.IsNullOrEmpty(entry.ClientAddressHash));
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Invitee, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("not-an-email", "member", "invitation.email.format", "email")]
    [InlineData("Name <a@example.test>", "member", "invitation.email.format", "email")]
    [InlineData(Invitee, "owner", "invitation.role.invalid", "role")]
    [InlineData(Invitee, "platformAdministrator", "invitation.role.invalid", "role")]
    [InlineData(Invitee, null, "invitation.role.invalid", "role")]
    public async Task AnInvalidEmailOrRoleAnswers400OnTheFieldAndStoresNothing(string email, string? role, string code, string field)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.PostAsync(scenario.InvitationsPath, new { email, role, language = "en" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, code).ConfigureAwait(true);
        Assert.Equal(code, problem.RootElement.GetProperty("errors").GetProperty(field)[0].GetString());
        Assert.Empty(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Empty(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task AnAddressWithAPendingInvitationAnswers409AlreadyPendingIgnoringCase()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        _ = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee).ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.PostAsync(scenario.InvitationsPath, new { email = "INVITEE@Example.test", role = "member", language = "en" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "invitation.alreadyPending").ConfigureAwait(true);
        _ = Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Theory]
    [InlineData(MembershipStatus.Active)]
    [InlineData(MembershipStatus.Blocked)]
    public async Task AnActiveOrBlockedMemberAnswers409AlreadyMemberWithoutAnInvitation(MembershipStatus status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        _ = await scenario.AddMemberAsync(Invitee, "Existing Person", status: status).ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.PostAsync(scenario.InvitationsPath, new { email = Invitee, role = "member", language = "en" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "membership.alreadyMember").ConfigureAwait(true);
        Assert.Empty(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.MemberInvited, TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task ARemovedPersonAndAnAccountOfAnotherOrganizationCanBeInvitedWithTheSameAnswer()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededOrganization other = await OrganizationSeed.SeedAsync(fixture, "Other", "other@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        _ = await scenario.AddMemberAsync("removed@example.test", "Removed Person", status: MembershipStatus.Removed).ConfigureAwait(true);
        _ = await OrganizationMembershipSeed.AddMemberAsync(fixture, scenario.Api, "elsewhere@example.test", "Elsewhere Person", other.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage removed = await scenario.Administrator.Session.PostAsync(scenario.InvitationsPath, new { email = "removed@example.test", role = "member", language = "en" }).ConfigureAwait(true);
        using HttpResponseMessage elsewhere = await scenario.Administrator.Session.PostAsync(scenario.InvitationsPath, new { email = "elsewhere@example.test", role = "member", language = "en" }).ConfigureAwait(true);
        using HttpResponseMessage unknown = await scenario.Administrator.Session.PostAsync(scenario.InvitationsPath, new { email = "nobody@example.test", role = "member", language = "en" }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, removed.StatusCode);
        Assert.Equal(HttpStatusCode.Created, elsewhere.StatusCode);
        Assert.Equal(HttpStatusCode.Created, unknown.StatusCode);
        Assert.Equal(3, (await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).Length);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 3, "the three invitation e-mails are delivered").ConfigureAwait(true);
    }

    [Fact]
    public async Task InvitingAgainAfterAnExpiryMarksTheOldRowExpiredAndCreatesANewOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        _ = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, Invitee, validity: TimeSpan.FromHours(-1)).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));

        using HttpResponseMessage response = await scenario.Administrator.Session.PostAsync(scenario.InvitationsPath, new { email = Invitee, role = "administrator", language = "en" }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Invitation[] invitations = await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);

        Assert.Equal([InvitationState.Expired, InvitationState.Pending], invitations.Select(invitation => invitation.State));
        Assert.Equal(MembershipRole.Administrator, invitations[1].OrganizationRole);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the invitation e-mail is delivered").ConfigureAwait(true);
    }

    [Fact]
    public async Task TwoSimultaneousInvitationsOfTheSameAddressCreateOneAndAnswer409ForTheOther()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount second = await scenario.SignInAsync("second-administrator@example.test", MembershipRole.Administrator).ConfigureAwait(true);
        object body = new { email = Invitee, role = "member", language = "en" };

        Task<HttpResponseMessage> first = scenario.Administrator.Session.PostAsync(scenario.InvitationsPath, body);
        Task<HttpResponseMessage> other = second.Session.PostAsync(scenario.InvitationsPath, body);
        HttpResponseMessage[] responses = await Task.WhenAll(first, other).ConfigureAwait(true);

        try
        {
            _ = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            HttpResponseMessage loser = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(loser, HttpStatusCode.Conflict, "invitation.alreadyPending").ConfigureAwait(true);
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }

        _ = Assert.Single(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the invitation e-mail is delivered").ConfigureAwait(true);
    }

    [Fact]
    public async Task AMemberGets403AndStoresNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount member = await scenario.SignInAsync("member@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await member.Session.PostAsync(scenario.InvitationsPath, new { email = Invitee, role = "administrator", language = "en" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        Assert.Empty(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Theory]
    [InlineData("outsider")]
    [InlineData("blocked")]
    [InlineData("removed")]
    [InlineData("platform")]
    public async Task AnyoneWithoutActiveAccessGetsTheSame404(string caller)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount account = caller switch
        {
            "blocked" => await scenario.SignInAsync("caller@example.test", MembershipRole.Administrator, MembershipStatus.Blocked).ConfigureAwait(true),
            "removed" => await scenario.SignInAsync("caller@example.test", MembershipRole.Administrator, MembershipStatus.Removed).ConfigureAwait(true),
            "platform" => await scenario.SignInPlatformAdministratorAsync("caller@example.test").ConfigureAwait(true),
            _ => await scenario.SignInAsync("caller@example.test", member: false).ConfigureAwait(true),
        };

        using HttpResponseMessage response = await account.Session.PostAsync(scenario.InvitationsPath, new { email = Invitee, role = "member", language = "en" }).ConfigureAwait(true);
        using HttpResponseMessage unknown = await account.Session.PostAsync($"/api/organizations/{Guid.CreateVersion7()}/invitations", new { email = Invitee, role = "member", language = "en" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Equal(await ProblemAssert.BodyWithoutTraceAsync(unknown).ConfigureAwait(true), await ProblemAssert.BodyWithoutTraceAsync(response).ConfigureAwait(true));
        Assert.Empty(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Theory]
    [InlineData(OrganizationStatus.Suspended)]
    [InlineData(OrganizationStatus.NeedsConfiguration)]
    public async Task ASuspendedOrNotYetConfiguredOrganizationAnswers404(OrganizationStatus status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: status).ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.PostAsync(scenario.InvitationsPath, new { email = Invitee, role = "member", language = "en" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Empty(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAnonymousRequestGets401AndAMissingAntiforgeryTokenGets400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using ApiSession anonymous = new(scenario.Api);

        using HttpResponseMessage unauthenticated = await anonymous.PostAsync(scenario.InvitationsPath, new { email = Invitee, role = "member", language = "en" }).ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await scenario.Administrator.Session.PostAsync(scenario.InvitationsPath, new { email = Invitee, role = "member", language = "en" }, withAntiforgery: false).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        using JsonDocument forgery = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Empty(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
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