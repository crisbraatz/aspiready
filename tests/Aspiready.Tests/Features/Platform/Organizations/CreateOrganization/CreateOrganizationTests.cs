using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Platform.Organizations.CreateOrganization;

[Trait("Category", "Integration")]
public sealed class CreateOrganizationTests : IAsyncLifetime
{
    private const string Path = "/api/platform/organizations";

    private const string ResponsibleEmail = "responsible@example.test";

    private static readonly Dictionary<string, string?> MultipleAllowed = new(StringComparer.Ordinal) { ["Organizations:AllowMultiple"] = "true" };

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.DiscardWorkerAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.OrganizationProvisioningQueue).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);

        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.OrganizationProvisioningQueue).ConfigureAwait(false);
    }

    [Fact]
    public async Task CreatingStoresTheOrganizationTheLocationTheInvitationTheAuditAndQueuesTheProvisioning()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(MultipleAllowed);
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "platform-admin@example.test").ConfigureAwait(true);

            using HttpResponseMessage response = await administrator.Session.PostAsync(Path, new { name = "  Acme   Learning ", responsibleEmail = ResponsibleEmail, language = "pt-BR" }).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
            Guid organizationId = body.RootElement.GetProperty("organizationId").GetGuid();

            PlatformDbContext platform = PlatformData.Open(fixture);
            await using (platform.ConfigureAwait(true))
            {
                Organization organization = await platform.Organizations.SingleAsync(candidate => candidate.Id == organizationId, cancellationToken).ConfigureAwait(true);
                DatabaseLocation location = await platform.DatabaseLocations.SingleAsync(candidate => candidate.OrganizationId == organizationId, cancellationToken).ConfigureAwait(true);
                Invitation invitation = await platform.Invitations.SingleAsync(candidate => candidate.OrganizationId == organizationId, cancellationToken).ConfigureAwait(true);

                Assert.Equal("Acme Learning", organization.Name);
                Assert.Equal("ACME LEARNING", organization.NormalizedName);
                Assert.Equal(OrganizationStatus.NeedsConfiguration, organization.Status);
                Assert.False(organization.IsInitial);
                Assert.Null(organization.ConfiguredAt);
                Assert.Equal(OrganizationDatabaseName.For(organizationId), location.DatabaseName);
                Assert.Null(location.LastMigratedAt);
                Assert.Equal(InvitationKind.Organization, invitation.Kind);
                Assert.Equal(InvitationState.Pending, invitation.State);
                Assert.Equal(MembershipRole.Administrator, invitation.OrganizationRole);
                Assert.False(invitation.GrantsPlatformAdministrator);
                Assert.Equal(ResponsibleEmail, invitation.Email);
                Assert.Equal("pt-BR", invitation.Language);
                Assert.Null(invitation.SentAt);
                Assert.Equal(fixture.Time.GetUtcNow().AddHours(24), invitation.ExpiresAt);

                AuditEntry[] audit = await platform.AuditEntries.Where(entry => entry.OrganizationId == organizationId).ToArrayAsync(cancellationToken).ConfigureAwait(true);

                Assert.Equal([AuditActions.InvitationPrepared, AuditActions.OrganizationCreated], audit.Select(entry => entry.Action).Order(StringComparer.Ordinal), StringComparer.Ordinal);
                Assert.All(audit, entry => Assert.Equal(administrator.AccountId, entry.ActorAccountId));
                Assert.All(audit, entry => Assert.False(string.IsNullOrEmpty(entry.ClientAddressHash)));
            }

            await Eventually.HoldsAsync(async () => await fixture.CountRabbitMqMessagesAsync(MessagingHostingExtensions.OrganizationProvisioningQueue).ConfigureAwait(false) == 1, "the provisioning message is queued").ConfigureAwait(true);
            Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(ResponsibleEmail, StringComparison.OrdinalIgnoreCase) || message.Contains("Acme", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task ASingleLanguageInstallationForcesTheConfiguredLanguage()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = new(MultipleAllowed, StringComparer.Ordinal) { ["Localization:Mode"] = "single", ["Localization:Language"] = "es" };
        ApiFactory api = fixture.CreateApi(settings);
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "single-language@example.test").ConfigureAwait(true);

            using HttpResponseMessage response = await administrator.Session.PostAsync(Path, new { name = "Escuela", responsibleEmail = ResponsibleEmail, language = "en" }).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal("es", (await ReadInvitationsAsync(fixture, cancellationToken).ConfigureAwait(true)).Single().Language);
        }
    }

    [Fact]
    public async Task ANonAdministratorGets403AndNothingIsWritten()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(MultipleAllowed);
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount person = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "plain-person@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage response = await person.Session.PostAsync(Path, Valid("Acme")).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
            await AssertNothingWrittenAsync(fixture, cancellationToken).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task AnAnonymousRequestGets401AndAMissingAntiforgeryTokenGets400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(MultipleAllowed);
        await using (api.ConfigureAwait(true))
        {
            using ApiSession anonymous = new(api);
            using HttpResponseMessage unauthenticated = await anonymous.PostAsync(Path, Valid("Acme")).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);

            using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "no-antiforgery@example.test").ConfigureAwait(true);
            using HttpResponseMessage withoutToken = await administrator.Session.PostAsync(Path, Valid("Acme"), withAntiforgery: false).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task ASingleOrganizationInstallationRefusesWith409()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "single-mode@example.test").ConfigureAwait(true);
        await SeedOrganizationAsync(fixture, "Initial", cancellationToken).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path, Valid("Another")).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "organization.multipleNotAllowed").ConfigureAwait(true);
        Assert.Equal(1, await CountOrganizationsAsync(fixture, cancellationToken).ConfigureAwait(true));
    }

    [Theory]
    [InlineData("Acme", "Acme")]
    [InlineData("acme", "Acme")]
    [InlineData("  ACME  ", "Acme")]
    public async Task ATakenNameAnswers409OnTheNameFieldIgnoringCaseAndSpacing(string second, string first)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(MultipleAllowed);
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "name-taken@example.test").ConfigureAwait(true);
            using HttpResponseMessage created = await administrator.Session.PostAsync(Path, Valid(first)).ConfigureAwait(true);

            using HttpResponseMessage taken = await administrator.Session.PostAsync(Path, Valid(second)).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(taken, HttpStatusCode.Conflict, "organization.name.taken").ConfigureAwait(true);
            Assert.Equal("organization.name.taken", problem.RootElement.GetProperty("errors").GetProperty("name")[0].GetString());
            Assert.Equal(1, await CountOrganizationsAsync(fixture, cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task ConcurrentCreationsWithTheSameNameHaveOneWinner()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(MultipleAllowed);
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "race-one@example.test").ConfigureAwait(true);
            using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "race-two@example.test").ConfigureAwait(true);

            HttpResponseMessage[] responses = await Task.WhenAll(
                administrator.Session.PostAsync(Path, Valid("Racing Name")),
                other.Session.PostAsync(Path, Valid("racing  name"))).ConfigureAwait(true);

            try
            {
                Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
                Assert.Equal(1, await CountOrganizationsAsync(fixture, cancellationToken).ConfigureAwait(true));
                _ = Assert.Single(await ReadInvitationsAsync(fixture, cancellationToken).ConfigureAwait(true));
            }
            finally
            {
                foreach (HttpResponseMessage response in responses)
                {
                    response.Dispose();
                }
            }
        }
    }

    [Fact]
    public async Task ADoubleSubmitCreatesOneOrganization()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(MultipleAllowed);
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "double-submit@example.test").ConfigureAwait(true);

            using HttpResponseMessage first = await administrator.Session.PostAsync(Path, Valid("Once")).ConfigureAwait(true);
            using HttpResponseMessage second = await administrator.Session.PostAsync(Path, Valid("Once")).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
            Assert.Equal(1, await CountOrganizationsAsync(fixture, cancellationToken).ConfigureAwait(true));
        }
    }

    [Theory]
    [InlineData("", ResponsibleEmail, "en", "organization.name.required")]
    [InlineData("   ", ResponsibleEmail, "en", "organization.name.required")]
    [InlineData("TooLong", ResponsibleEmail, "en", "organization.name.tooLong")]
    [InlineData("Acme\nLtd", ResponsibleEmail, "en", "organization.name.invalid")]
    [InlineData("Acme\u0000Ltd", ResponsibleEmail, "en", "organization.name.invalid")]
    [InlineData("Acme\u202ELtd", ResponsibleEmail, "en", "organization.name.invalid")]
    [InlineData("Acme\u200FLtd", ResponsibleEmail, "en", "organization.name.invalid")]
    [InlineData("Acme", "not-an-address", "en", "invitation.email.format")]
    [InlineData("Acme", "Display Name <person@example.test>", "en", "invitation.email.format")]
    [InlineData("Acme", "one@example.test, two@example.test", "en", "invitation.email.format")]
    [InlineData("Acme", "person@example.test\r\nBcc: victim@example.test", "en", "invitation.email.format")]
    [InlineData("Acme", "", "en", "invitation.email.format")]
    [InlineData("Acme", ResponsibleEmail, "fr", "language.unsupported")]
    public async Task InvalidInputAnswers400AndWritesNothing(string name, string email, string language, string code)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(MultipleAllowed);
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "invalid-input@example.test").ConfigureAwait(true);
            string effectiveName = string.Equals(name, "TooLong", StringComparison.Ordinal) ? new string('a', OrganizationName.MaxLength + 1) : name;

            using HttpResponseMessage response = await administrator.Session.PostAsync(Path, new { name = effectiveName, responsibleEmail = email, language }).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, code).ConfigureAwait(true);
            await AssertNothingWrittenAsync(fixture, cancellationToken).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task ThePlatformAdministratorCanBeTheResponsible()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(MultipleAllowed);
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "installer-self@example.test").ConfigureAwait(true);

            using HttpResponseMessage response = await administrator.Session.PostAsync(Path, new { name = "Second", responsibleEmail = "installer-self@example.test", language = "en" }).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Invitation invitation = (await ReadInvitationsAsync(fixture, cancellationToken).ConfigureAwait(true)).Single();
            Assert.Equal("installer-self@example.test", invitation.Email);
            Assert.False(invitation.GrantsPlatformAdministrator);
            Assert.Equal(MembershipRole.Administrator, invitation.OrganizationRole);
        }
    }

    private static object Valid(string name)
    {
        return new { name, responsibleEmail = ResponsibleEmail, language = "en" };
    }

    private static async Task AssertNothingWrittenAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        Assert.Equal(0, await CountOrganizationsAsync(fixture, cancellationToken).ConfigureAwait(false));
        Assert.Empty(await ReadInvitationsAsync(fixture, cancellationToken).ConfigureAwait(false));
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<int> CountOrganizationsAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Organizations.CountAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<Invitation[]> ReadInvitationsAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Invitations.AsNoTracking().ToArrayAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task SeedOrganizationAsync(IntegrationFixture fixture, string name, CancellationToken cancellationToken)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Organizations.Add(new Organization { Id = Guid.CreateVersion7(), Name = name, NormalizedName = OrganizationName.Normalize(name), Status = OrganizationStatus.Active, IsInitial = true, CreatedAt = fixture.Time.GetUtcNow() });
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}