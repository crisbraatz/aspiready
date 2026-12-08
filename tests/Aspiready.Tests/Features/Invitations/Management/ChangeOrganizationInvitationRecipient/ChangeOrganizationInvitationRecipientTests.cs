using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;


namespace Aspiready.Tests.Features.Invitations.Management.ChangeOrganizationInvitationRecipient;

[Trait("Category", "Integration")]
public sealed class ChangeOrganizationInvitationRecipientTests : IAsyncLifetime
{
    private const string Responsible = "responsible@example.test";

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
    public async Task ChangingInvalidatesThePreviousInvitationAndSendsTheNewAddressTheLink()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "change-admin@example.test").ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));

        using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded), new { email = $"  {Replacement}  ", language = "pt-BR" }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the invitation e-mail is delivered").ConfigureAwait(true);

        Invitation[] invitations = await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true);

        Assert.Equal([InvitationState.Revoked, InvitationState.Pending], invitations.Select(invitation => invitation.State));
        Assert.Equal(Responsible, invitations[0].Email);
        Assert.Equal(Replacement, invitations[1].Email);
        Assert.Equal(Replacement.ToUpperInvariant(), invitations[1].NormalizedEmail);
        Assert.Equal("pt-BR", invitations[1].Language);
        Assert.Equal(Replacement, fixture.Emails.Delivered[0].RecipientAddress);
        Assert.Contains("/pt-BR/invitation#token=", fixture.Emails.Delivered[0].TextBody, StringComparison.Ordinal);
        Assert.Equal(1, await CountAuditAsync(fixture, AuditActions.InvitationRecipientChanged, cancellationToken).ConfigureAwait(true));
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Replacement, StringComparison.OrdinalIgnoreCase) || message.Contains(Responsible, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ChangingAfterACancellationInvitesTheNewAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, state: InvitationState.Revoked).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "change-cancelled@example.test").ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));

        using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded), new { email = Replacement, language = "en" }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Invitation[] invitations = await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true);

        Assert.Equal([InvitationState.Revoked, InvitationState.Pending], invitations.Select(invitation => invitation.State));
        Assert.Equal(Replacement, invitations[1].Email);
        Assert.Null(invitations[1].SentAt);
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task ASingleLanguageInstallationForcesTheConfiguredLanguage()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible).ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["Localization:Mode"] = "single", ["Localization:Language"] = "es" });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "change-single@example.test").ConfigureAwait(true);
            fixture.Time.Advance(TimeSpan.FromMinutes(1));

            using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded), new { email = Replacement, language = "en" }).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal("es", (await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true))[1].Language);
        }
    }

    [Theory]
    [InlineData("not-an-address", "en", "invitation.email.format")]
    [InlineData("Display Name <person@example.test>", "en", "invitation.email.format")]
    [InlineData("one@example.test, two@example.test", "en", "invitation.email.format")]
    [InlineData("person@example.test\r\nBcc: victim@example.test", "en", "invitation.email.format")]
    [InlineData("", "en", "invitation.email.format")]
    [InlineData(Replacement, "fr", "language.unsupported")]
    public async Task InvalidInputAnswers400AndChangesNothing(string email, string language, string code)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "change-invalid@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded), new { email, language }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, code).ConfigureAwait(true);
        Invitation invitation = Assert.Single(await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));

        Assert.Equal(InvitationState.Pending, invitation.State);
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Theory]
    [InlineData(InvitationState.Accepted, OrganizationStatus.NeedsConfiguration)]
    [InlineData(InvitationState.Pending, OrganizationStatus.Active)]
    public async Task AnAcceptedInvitationOrAnActiveOrganizationAnswers409(InvitationState state, OrganizationStatus status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, state: state, provisioned: true, status: status).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "change-conflict@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded), new { email = Replacement, language = "en" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "invitation.notPending").ConfigureAwait(true);
        Assert.Equal(state, Assert.Single(await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task ANonAdministratorGets403AndAnUnknownOrganizationGets404()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount person = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "change-person@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "change-unknown@example.test").ConfigureAwait(true);
        object body = new { email = Replacement, language = "en" };

        using HttpResponseMessage forbidden = await person.Session.RequestAsync(HttpMethod.Put, Path(seeded), body).ConfigureAwait(true);
        using HttpResponseMessage unknown = await administrator.Session.RequestAsync(HttpMethod.Put, $"/api/platform/organizations/{Guid.CreateVersion7()}/invitation", body).ConfigureAwait(true);

        using JsonDocument forbiddenProblem = await ProblemAssert.HoldsAsync(forbidden, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument unknownProblem = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Equal(InvitationState.Pending, Assert.Single(await OrganizationSeed.InvitationsAsync(fixture, seeded.Organization.Id).ConfigureAwait(true)).State);
    }

    private static string Path(SeededOrganization seeded)
    {
        return $"/api/platform/organizations/{seeded.Organization.Id}/invitation";
    }

    private static async Task<int> CountAuditAsync(IntegrationFixture fixture, string action, CancellationToken cancellationToken)
    {
        return await BootstrapTestSupport.CountAuditEntriesAsync(fixture, action, cancellationToken).ConfigureAwait(false);
    }
}