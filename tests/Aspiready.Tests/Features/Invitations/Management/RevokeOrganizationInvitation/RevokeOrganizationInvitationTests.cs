using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Invitations.Management.RevokeOrganizationInvitation;

[Trait("Category", "Integration")]
public sealed class RevokeOrganizationInvitationTests : IAsyncLifetime
{
    private const string Responsible = "responsible@example.test";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task CancellingRevokesTheInvitationKeepsTheOrganizationAndAuditsIt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "revoke-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Delete, Path(seeded)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Invitation invitation = await platform.Invitations.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);
            Organization organization = await platform.Organizations.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);
            AuditEntry entry = await platform.AuditEntries.AsNoTracking().SingleAsync(candidate => candidate.Action == AuditActions.InvitationRevoked, cancellationToken).ConfigureAwait(true);

            Assert.Equal(InvitationState.Revoked, invitation.State);
            Assert.Equal(OrganizationStatus.NeedsConfiguration, organization.Status);
            Assert.Equal(administrator.AccountId, entry.ActorAccountId);
            Assert.Equal(invitation.Id, entry.SubjectId);
            Assert.False(string.IsNullOrEmpty(entry.ClientAddressHash));
        }

        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(true));
    }

    [Theory]
    [InlineData(InvitationState.Revoked, OrganizationStatus.NeedsConfiguration)]
    [InlineData(InvitationState.Expired, OrganizationStatus.NeedsConfiguration)]
    [InlineData(InvitationState.Accepted, OrganizationStatus.NeedsConfiguration)]
    [InlineData(InvitationState.Pending, OrganizationStatus.Active)]
    public async Task WithoutAPendingInvitationOnAnOrganizationThatNeedsConfigurationItAnswers409(InvitationState state, OrganizationStatus status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, state: state, provisioned: true, status: status).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "revoke-conflict@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Delete, Path(seeded)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "invitation.notPending").ConfigureAwait(true);
        Assert.Equal(state, Assert.Single(await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true)).State);
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.InvitationRevoked, TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task CancellingTwiceAnswers409TheSecondTime()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "revoke-twice@example.test").ConfigureAwait(true);

        using HttpResponseMessage first = await administrator.Session.RequestAsync(HttpMethod.Delete, Path(seeded)).ConfigureAwait(true);
        using HttpResponseMessage second = await administrator.Session.RequestAsync(HttpMethod.Delete, Path(seeded)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(second, HttpStatusCode.Conflict, "invitation.notPending").ConfigureAwait(true);
    }

    [Fact]
    public async Task ANonAdministratorGets403AnUnknownOrganizationGets404AndAMissingAntiforgeryTokenGets400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount person = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "revoke-person@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "revoke-unknown@example.test").ConfigureAwait(true);

        using HttpResponseMessage forbidden = await person.Session.RequestAsync(HttpMethod.Delete, Path(seeded)).ConfigureAwait(true);
        using HttpResponseMessage unknown = await administrator.Session.RequestAsync(HttpMethod.Delete, $"/api/platform/organizations/{Guid.CreateVersion7()}/invitation").ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await administrator.Session.RequestAsync(HttpMethod.Delete, Path(seeded), withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument forbiddenProblem = await ProblemAssert.HoldsAsync(forbidden, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument unknownProblem = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument forgery = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Equal(InvitationState.Pending, Assert.Single(await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true)).State);
    }

    private static string Path(SeededOrganization seeded)
    {
        return $"/api/platform/organizations/{seeded.Organization.Id}/invitation";
    }
}