using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Invitations.Acceptance.AcceptInvitation;

[Trait("Category", "Integration")]
public sealed class AcceptOrganizationInvitationTests : IAsyncLifetime
{
    private const string Responsible = "responsible@example.test";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ANewPersonBecomesAdministratorOfTheOrganizationWithoutPlatformGrants()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, withToken: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api, clientAddress: "203.0.113.90");
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token!).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, "Rita Responsible").ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, "Rita Responsible", authenticator.Create(options)).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(seeded.Organization.Id, body.RootElement.GetProperty("organizationId").GetGuid());

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Membership membership = await platform.Memberships.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);
            Invitation invitation = await platform.Invitations.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(seeded.Organization.Id, membership.OrganizationId);
            Assert.Equal(MembershipRole.Administrator, membership.Role);
            Assert.Equal(InvitationState.Accepted, invitation.State);
            Assert.Equal(membership.AccountId, invitation.AcceptedByAccountId);
            Assert.Empty(await platform.PlatformAdministrators.ToListAsync(cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task AnAddressThatAlreadyHasAnAccountCannotCreateAnotherOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, withToken: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount existing = await PlatformAdministratorSeed.SignedInAsync(fixture, api, Responsible, platformAdministrator: false).ConfigureAwait(true);
        using ApiSession session = new(api, clientAddress: "203.0.113.91");
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token!).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, "Rita Responsible").ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, "Rita Responsible", authenticator.Create(options)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
        Assert.Equal(InvitationState.Pending, Assert.Single(await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task TheExchangeSummaryNamesTheOrganizationAndTellsWhetherTheAccountExists()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, withToken: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession first = new(api);
        using HttpResponseMessage before = await InvitationFlow.ExchangeAsync(first, seeded.Token!).ConfigureAwait(true);
        using JsonDocument newPerson = JsonDocument.Parse(await before.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using SeededAccount existing = await PlatformAdministratorSeed.SignedInAsync(fixture, api, Responsible, platformAdministrator: false).ConfigureAwait(true);
        using ApiSession second = new(api);

        using HttpResponseMessage after = await InvitationFlow.ExchangeAsync(second, seeded.Token!).ConfigureAwait(true);
        using JsonDocument knownPerson = JsonDocument.Parse(await after.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal("organization", newPerson.RootElement.GetProperty("kind").GetString());
        Assert.Equal("Acme", newPerson.RootElement.GetProperty("organizationName").GetString());
        Assert.False(newPerson.RootElement.GetProperty("accountExists").GetBoolean());
        Assert.True(knownPerson.RootElement.GetProperty("accountExists").GetBoolean());
    }
}