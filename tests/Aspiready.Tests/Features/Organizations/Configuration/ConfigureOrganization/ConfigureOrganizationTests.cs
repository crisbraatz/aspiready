using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Organizations.Configuration.ConfigureOrganization;

[Trait("Category", "Integration")]
public sealed class ConfigureOrganizationTests : IAsyncLifetime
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
    public async Task ConfiguringStoresTheCleanedNameActivatesTheOrganizationAndAuditsIt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Placeholder", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-admin@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path(seeded), new { name = "  Acme   Labs  " }).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Organization organization = await platform.Organizations.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);
            AuditEntry entry = await platform.AuditEntries.AsNoTracking().SingleAsync(candidate => candidate.Action == AuditActions.OrganizationConfigured, cancellationToken).ConfigureAwait(true);

            Assert.Equal("Acme Labs", organization.Name);
            Assert.Equal("ACME LABS", organization.NormalizedName);
            Assert.Equal(OrganizationStatus.Active, organization.Status);
            Assert.Equal(fixture.Time.GetUtcNow(), organization.ConfiguredAt);
            Assert.Equal(administrator.AccountId, entry.ActorAccountId);
            Assert.Equal(organization.Id, entry.SubjectId);
            Assert.False(string.IsNullOrEmpty(entry.ClientAddressHash));
        }
    }

    [Theory]
    [InlineData("", "organization.name.required")]
    [InlineData("   ", "organization.name.required")]
    [InlineData("Acme\nLabs", "organization.name.invalid")]
    [InlineData("Acme\u0000Labs", "organization.name.invalid")]
    [InlineData("Acme\u202ELabs", "organization.name.invalid")]
    [InlineData("Acme\u200FLabs", "organization.name.invalid")]
    public async Task AnEmptyOrInvalidNameAnswers400AndChangesNothing(string name, string code)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Placeholder", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-empty@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path(seeded), new { name }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, code).ConfigureAwait(true);
        Assert.Equal(OrganizationStatus.NeedsConfiguration, await StatusAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
    }

    [Fact]
    public async Task ANameOverOneHundredCharactersAnswers400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Placeholder", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-long@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path(seeded), new { name = new string('a', 101) }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "organization.name.tooLong").ConfigureAwait(true);
        Assert.Equal(OrganizationStatus.NeedsConfiguration, await StatusAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
    }

    [Fact]
    public async Task ANameTakenIgnoringCaseAnswers409OnTheNameField()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await OrganizationSeed.SeedAsync(fixture, "Acme Labs", "other@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Placeholder", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-taken@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path(seeded), new { name = "acme  LABS" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "organization.name.taken").ConfigureAwait(true);
        Assert.Equal("organization.name.taken", problem.RootElement.GetProperty("errors").GetProperty("name")[0].GetString());
    }

    [Fact]
    public async Task AnActiveOrganizationAnswers409AlreadyConfigured()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-active@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path(seeded), new { name = "Other" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "organization.alreadyConfigured").ConfigureAwait(true);
    }

    [Fact]
    public async Task AnOrganizationStillPreparingAnswers409Preparing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Placeholder", Responsible).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-preparing@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path(seeded), new { name = "Acme" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "organization.preparing").ConfigureAwait(true);
        Assert.Equal(OrganizationStatus.NeedsConfiguration, await StatusAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
    }

    [Fact]
    public async Task AMemberWhoIsNotAnAdministratorGets403AndOthersGet404LikeAnUnknownOrganization()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Placeholder", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount member = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-member@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount stranger = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-stranger@example.test", organizationId: null).ConfigureAwait(true);
        using SeededAccount platformAdministrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-platform@example.test", organizationId: null, platformAdministrator: true).ConfigureAwait(true);

        using HttpResponseMessage asMember = await member.Session.PostAsync(Path(seeded), new { name = "Acme" }).ConfigureAwait(true);
        using HttpResponseMessage asStranger = await stranger.Session.PostAsync(Path(seeded), new { name = "Acme" }).ConfigureAwait(true);
        using HttpResponseMessage asPlatform = await platformAdministrator.Session.PostAsync(Path(seeded), new { name = "Acme" }).ConfigureAwait(true);
        using HttpResponseMessage unknown = await stranger.Session.PostAsync($"/api/organizations/{Guid.NewGuid()}/configuration", new { name = "Acme" }).ConfigureAwait(true);

        using JsonDocument forbidden = await ProblemAssert.HoldsAsync(asMember, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument notFound = await ProblemAssert.HoldsAsync(asStranger, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument platformNotFound = await ProblemAssert.HoldsAsync(asPlatform, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument unknownNotFound = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Equal(OrganizationStatus.NeedsConfiguration, await StatusAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
    }

    [Fact]
    public async Task ASuspendedOrganizationAnswers404LikeAnUnknownOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Placeholder", Responsible, provisioned: true, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-suspended@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.PostAsync(Path(seeded), new { name = "Acme" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Equal(OrganizationStatus.Suspended, await StatusAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
    }

    [Fact]
    public async Task TwoParallelConfigurationsLetOneSucceedAndAnswer409AlreadyConfiguredToTheOther()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Placeholder", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount first = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-race-a@example.test", seeded.Organization.Id).ConfigureAwait(true);
        using SeededAccount second = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-race-b@example.test", seeded.Organization.Id).ConfigureAwait(true);

        Task<HttpResponseMessage> a = first.Session.PostAsync(Path(seeded), new { name = "Acme" });
        Task<HttpResponseMessage> b = second.Session.PostAsync(Path(seeded), new { name = "Acme" });
        HttpResponseMessage[] responses = await Task.WhenAll(a, b).ConfigureAwait(true);

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.NoContent));
            HttpResponseMessage conflict = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(conflict, HttpStatusCode.Conflict, "organization.alreadyConfigured").ConfigureAwait(true);
            Assert.Equal(OrganizationStatus.Active, await StatusAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task WithoutASessionOrAntiforgeryTheRequestIsRefused()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Placeholder", Responsible, provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "configure-guard@example.test", seeded.Organization.Id).ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage withoutSession = await anonymous.PostAsync(Path(seeded), new { name = "Acme" }).ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await administrator.Session.PostAsync(Path(seeded), new { name = "Acme" }, withAntiforgery: false).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, withoutSession.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
        Assert.Equal(OrganizationStatus.NeedsConfiguration, await StatusAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
    }

    private static string Path(SeededOrganization seeded)
    {
        return $"/api/organizations/{seeded.Organization.Id}/configuration";
    }

    private static async Task<OrganizationStatus> StatusAsync(IntegrationFixture fixture, Guid organizationId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Organizations.AsNoTracking().Where(organization => organization.Id == organizationId).Select(organization => organization.Status).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}