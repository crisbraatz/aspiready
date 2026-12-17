using System.Globalization;
using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Organizations.Settings.RenameOrganization;

[Trait("Category", "Integration")]
public sealed class RenameOrganizationTests : IAsyncLifetime
{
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
    public async Task RenamingWithTheCurrentVersionStoresTheCleanedNameAndAuditsIt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "rename-admin@example.test", seeded.Organization.Id).ConfigureAwait(true);
        uint version = await VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "  Acme   Global " }, ifMatch: $"\"{Header(version)}\"").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Organization organization = await platform.Organizations.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);
            AuditEntry entry = await platform.AuditEntries.AsNoTracking().SingleAsync(candidate => candidate.Action == AuditActions.OrganizationRenamed, cancellationToken).ConfigureAwait(true);

            Assert.Equal("Acme Global", organization.Name);
            Assert.Equal("ACME GLOBAL", organization.NormalizedName);
            Assert.NotEqual(version, organization.Version);
            Assert.Equal(administrator.AccountId, entry.ActorAccountId);
            Assert.Equal(organization.Id, entry.SubjectId);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-number")]
    [InlineData("1")]
    public async Task AMissingMalformedOrStaleVersionAnswers412AndChangesNothing(string? ifMatch)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "rename-stale@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "Other" }, ifMatch: ifMatch).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.PreconditionFailed, "organization.versionMismatch").ConfigureAwait(true);
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.OrganizationRenamed, TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheVersionIsStaleAfterAnotherRename()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "rename-twice@example.test", seeded.Organization.Id).ConfigureAwait(true);
        uint version = await VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true);
        using HttpResponseMessage first = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "First" }, ifMatch: Header(version)).ConfigureAwait(true);

        using HttpResponseMessage second = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "Second" }, ifMatch: Header(version)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(second, HttpStatusCode.PreconditionFailed, "organization.versionMismatch").ConfigureAwait(true);
    }

    [Fact]
    public async Task ANameTakenIgnoringCaseAnswers409AndKeepingTheOwnNameIsAllowed()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await OrganizationSeed.SeedAsync(fixture, "Taken Name", "other@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "rename-taken@example.test", seeded.Organization.Id).ConfigureAwait(true);
        uint version = await VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage taken = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "taken  NAME" }, ifMatch: Header(version)).ConfigureAwait(true);
        using HttpResponseMessage own = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "ACME" }, ifMatch: Header(version)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(taken, HttpStatusCode.Conflict, "organization.name.taken").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, own.StatusCode);
    }

    [Fact]
    public async Task ConcurrentRenamesToTheSameNameLetOneWinAndMapTheOtherTo409()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization first = await OrganizationSeed.SeedAsync(fixture, "First", "a@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededOrganization second = await OrganizationSeed.SeedAsync(fixture, "Second", "b@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount firstAdministrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "rename-race-a@example.test", first.Organization.Id).ConfigureAwait(true);
        using SeededAccount secondAdministrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "rename-race-b@example.test", second.Organization.Id).ConfigureAwait(true);
        uint firstVersion = await VersionAsync(firstAdministrator, first.Organization.Id).ConfigureAwait(true);
        uint secondVersion = await VersionAsync(secondAdministrator, second.Organization.Id).ConfigureAwait(true);

        Task<HttpResponseMessage> a = firstAdministrator.Session.RequestAsync(HttpMethod.Put, Path(first.Organization.Id), new { name = "Same Name" }, ifMatch: Header(firstVersion));
        Task<HttpResponseMessage> b = secondAdministrator.Session.RequestAsync(HttpMethod.Put, Path(second.Organization.Id), new { name = "same name" }, ifMatch: Header(secondVersion));
        HttpResponseMessage[] responses = await Task.WhenAll(a, b).ConfigureAwait(true);

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.NoContent));
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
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
    public async Task AnInvalidNameAnswers400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "rename-invalid@example.test", seeded.Organization.Id).ConfigureAwait(true);
        uint version = await VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage empty = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "  " }, ifMatch: Header(version)).ConfigureAwait(true);
        using HttpResponseMessage tooLong = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = new string('a', 101) }, ifMatch: Header(version)).ConfigureAwait(true);
        using HttpResponseMessage controlCharacter = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "Acme\nGlobal" }, ifMatch: Header(version)).ConfigureAwait(true);
        using HttpResponseMessage bidirectionalCharacter = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "Acme\u202EGlobal" }, ifMatch: Header(version)).ConfigureAwait(true);

        using JsonDocument required = await ProblemAssert.HoldsAsync(empty, HttpStatusCode.BadRequest, "organization.name.required").ConfigureAwait(true);
        using JsonDocument tooLongProblem = await ProblemAssert.HoldsAsync(tooLong, HttpStatusCode.BadRequest, "organization.name.tooLong").ConfigureAwait(true);
        using JsonDocument controlProblem = await ProblemAssert.HoldsAsync(controlCharacter, HttpStatusCode.BadRequest, "organization.name.invalid").ConfigureAwait(true);
        using JsonDocument bidirectionalProblem = await ProblemAssert.HoldsAsync(bidirectionalCharacter, HttpStatusCode.BadRequest, "organization.name.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task AMemberGets403AndOthersGet404()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount member = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "rename-member@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount stranger = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "rename-stranger@example.test", organizationId: null).ConfigureAwait(true);

        using HttpResponseMessage asMember = await member.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "Other" }, ifMatch: "1").ConfigureAwait(true);
        using HttpResponseMessage asStranger = await stranger.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "Other" }, ifMatch: "1").ConfigureAwait(true);

        using JsonDocument forbidden = await ProblemAssert.HoldsAsync(asMember, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument notFound = await ProblemAssert.HoldsAsync(asStranger, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task ASuspendedOrganizationAnswers404()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "rename-suspended@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "Other" }, ifMatch: "1").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task RenamesAndConfigurationsShareAPerAccountLimit()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:OrganizationChanges:PermitLimit"] = "2",
            ["RateLimiting:OrganizationChanges:Window"] = "00:00:30",
        });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "rename-limited@example.test", seeded.Organization.Id).ConfigureAwait(true);

            using HttpResponseMessage rename = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "Other" }, ifMatch: "1").ConfigureAwait(true);
            using HttpResponseMessage configure = await administrator.Session.PostAsync($"/api/organizations/{seeded.Organization.Id}/configuration", new { name = "Other" }).ConfigureAwait(true);
            using HttpResponseMessage limited = await administrator.Session.RequestAsync(HttpMethod.Put, Path(seeded.Organization.Id), new { name = "Other" }, ifMatch: "1").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.PreconditionFailed, rename.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, configure.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(limited.Headers.Contains("Retry-After"));
        }
    }

    private static string Header(uint version)
    {
        return version.ToString(CultureInfo.InvariantCulture);
    }

    private static string Path(Guid organizationId)
    {
        return $"/api/organizations/{organizationId}/name";
    }

    private static async Task<uint> VersionAsync(SeededAccount administrator, Guid organizationId)
    {
        using HttpResponseMessage response = await administrator.Session.GetAsync($"/api/organizations/{organizationId}").ConfigureAwait(false);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));

        return body.RootElement.GetProperty("version").GetUInt32();
    }
}