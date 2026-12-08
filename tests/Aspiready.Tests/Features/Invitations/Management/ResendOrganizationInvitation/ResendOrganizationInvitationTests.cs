using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Invitations.Management.ResendOrganizationInvitation;

[Trait("Category", "Integration")]
public sealed class ResendOrganizationInvitationTests : IAsyncLifetime
{
    private const string Responsible = "responsible@example.test";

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
    public async Task ResendingReplacesThePendingInvitationAndSendsTheNewLinkWhenTheDatabaseIsReady()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, "es", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-admin@example.test").ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromHours(2));

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path(seeded), body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the new invitation e-mail is delivered").ConfigureAwait(true);

        Invitation[] invitations = await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true);

        Assert.Equal(2, invitations.Length);
        Assert.Equal(InvitationState.Revoked, invitations[0].State);
        Assert.Equal(InvitationState.Pending, invitations[1].State);
        Assert.Equal(Responsible, invitations[1].Email);
        Assert.Equal("es", invitations[1].Language);
        Assert.Equal(fixture.Time.GetUtcNow().AddHours(24), invitations[1].ExpiresAt);
        Assert.Equal(InvitationKind.Organization, invitations[1].Kind);
        Assert.False(invitations[1].GrantsPlatformAdministrator);
        await Eventually.HoldsAsync(async () => (await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(false))[1].SentAt is not null, "the send is committed").ConfigureAwait(true);
        Assert.Equal(Responsible, fixture.Emails.Delivered[0].RecipientAddress);
        Assert.Contains("/es/invitation#token=", fixture.Emails.Delivered[0].TextBody, StringComparison.Ordinal);
        AuditEntry entry = await ReadSingleAuditAsync(fixture, AuditActions.InvitationResent, cancellationToken).ConfigureAwait(true);

        Assert.Equal(administrator.AccountId, entry.ActorAccountId);
        Assert.Equal(seeded.Organization.Id, entry.OrganizationId);
        Assert.Equal(invitations[1].Id, entry.SubjectId);
        Assert.False(string.IsNullOrEmpty(entry.ClientAddressHash));
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Responsible, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ResendingWhileThePreparationIsRunningSendsNothingYet()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-preparing@example.test").ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path(seeded), body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Invitation[] invitations = await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true);

        Assert.Equal([InvitationState.Revoked, InvitationState.Pending], invitations.Select(invitation => invitation.State));
        Assert.Null(invitations[1].SentAt);
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Empty(fixture.Emails.Delivered);
    }

    [Theory]
    [InlineData(InvitationState.Revoked)]
    [InlineData(InvitationState.Expired)]
    public async Task ResendingAfterACancellationOrAnExpiryInvitesTheSameAddressAgain(InvitationState state)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, state: state, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-again@example.test").ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path(seeded), body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Invitation[] invitations = await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true);

        Assert.Equal([state, InvitationState.Pending], invitations.Select(invitation => invitation.State));
        Assert.Equal(Responsible, invitations[1].Email);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the invitation e-mail is delivered").ConfigureAwait(true);
    }

    [Fact]
    public async Task AnExpiredButStillPendingRowIsRevokedAndReplaced()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, provisioned: true).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromHours(30));
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-lapsed@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path(seeded), body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Invitation[] invitations = await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true);

        Assert.Equal([InvitationState.Revoked, InvitationState.Pending], invitations.Select(invitation => invitation.State));
    }

    [Theory]
    [InlineData(InvitationState.Accepted, OrganizationStatus.NeedsConfiguration)]
    [InlineData(InvitationState.Pending, OrganizationStatus.Active)]
    public async Task AnAcceptedInvitationOrAnActiveOrganizationAnswers409AndChangesNothing(InvitationState state, OrganizationStatus status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, state: state, provisioned: true, status: status).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-conflict@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path(seeded), body: null).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "invitation.notPending").ConfigureAwait(true);
        Invitation invitation = Assert.Single(await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));

        Assert.Equal(state, invitation.State);
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.InvitationResent, TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Empty(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task AnUnknownOrganizationAnswers404()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-unknown@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.PostAsync($"/api/platform/organizations/{Guid.CreateVersion7()}/invitation/resend", body: null).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task ANonAdministratorGets403AnAnonymousRequestGets401AndAMissingAntiforgeryTokenGets400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount person = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-person@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "resend-forgery@example.test").ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage forbidden = await person.Session.PostAsync(Path(seeded), body: null).ConfigureAwait(true);
        using HttpResponseMessage unauthenticated = await anonymous.PostAsync(Path(seeded), body: null).ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await administrator.Session.PostAsync(Path(seeded), body: null, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(forbidden, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument forgery = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Equal(InvitationState.Pending, Assert.Single(await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true)).State);
    }

    private static string Path(SeededOrganization seeded)
    {
        return $"/api/platform/organizations/{seeded.Organization.Id}/invitation/resend";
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