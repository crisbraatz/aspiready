using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Invitations.Acceptance.JoinOrganization;

[Trait("Category", "Integration")]
public sealed class JoinOrganizationTests : IAsyncLifetime
{
    private const string Responsible = "responsible@example.test";

    private const string MembershipPath = "/api/invitations/current/membership";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TheInvitedAccountBecomesAdministratorConsumesTheInvitationAndAuditsIt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, withToken: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, Responsible, platformAdministrator: false).ConfigureAwait(true);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(account.Session, seeded.Token!).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.PostAsync(MembershipPath, body: null).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(seeded.Organization.Id, body.RootElement.GetProperty("organizationId").GetGuid());

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Membership membership = await platform.Memberships.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);
            Invitation invitation = await platform.Invitations.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);
            List<string> actions = await platform.AuditEntries.AsNoTracking().Select(entry => entry.Action).ToListAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(account.AccountId, membership.AccountId);
            Assert.Equal(seeded.Organization.Id, membership.OrganizationId);
            Assert.Equal(MembershipRole.Administrator, membership.Role);
            Assert.Equal(MembershipStatus.Active, membership.Status);
            Assert.Equal(InvitationState.Accepted, invitation.State);
            Assert.Equal(account.AccountId, invitation.AcceptedByAccountId);
            Assert.Contains(AuditActions.InvitationAccepted, actions, StringComparer.Ordinal);
            Assert.Contains(AuditActions.MembershipGranted, actions, StringComparer.Ordinal);
            Assert.Empty(await platform.PlatformAdministrators.ToListAsync(cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task AnotherAccountIsRefusedWithoutRevealingTheInvitedAddress()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, withToken: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "other@example.test", platformAdministrator: false).ConfigureAwait(true);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(other.Session, seeded.Token!).ConfigureAwait(true);

        using HttpResponseMessage response = await other.Session.PostAsync(MembershipPath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);
        string raw = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "invitation.wrongAccount").ConfigureAwait(true);
        Assert.DoesNotContain(Responsible, raw, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(InvitationState.Pending, Assert.Single(await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true)).State);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Empty(await platform.Memberships.ToListAsync(cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task WithoutASessionOrAnAcceptanceCookieItIsRefused()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, withToken: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(anonymous, seeded.Token!).ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, Responsible, platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage withoutSession = await anonymous.PostAsync(MembershipPath, body: null).ConfigureAwait(true);
        using HttpResponseMessage withoutCookie = await account.Session.PostAsync(MembershipPath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, withoutSession.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutCookie.StatusCode);
        Assert.Equal(InvitationState.Pending, Assert.Single(await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AnExpiredInvitationAnswers410AndGrantsNothing()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, withToken: true, validity: TimeSpan.FromMinutes(10)).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, Responsible, platformAdministrator: false).ConfigureAwait(true);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(account.Session, seeded.Token!).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(11));

        using HttpResponseMessage response = await account.Session.PostAsync(MembershipPath, body: null).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Gone, "invitation.expired").ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Empty(await platform.Memberships.ToListAsync(cancellationToken).ConfigureAwait(true));
        }
    }
}