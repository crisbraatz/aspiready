using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Organizations.Logo;
using Aspiready.Core.Infrastructure.Storage;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Infrastructure.Storage;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Logo;

[Trait("Category", "Integration")]
public sealed class RemoveOrganizationLogoTests : IAsyncLifetime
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
    public async Task RemovingClearsTheLogoAuditsItAndDeletesTheObjectThroughTheWorker()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "remove-admin@example.test", seeded.Organization.Id).ConfigureAwait(true);
        using HttpResponseMessage upload = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Png(), UploadOrganizationLogoTests.Header(await UploadOrganizationLogoTests.VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true))).ConfigureAwait(true);
        Guid logo = (await UploadOrganizationLogoTests.LogoVersionAsync(fixture, seeded.Organization.Id).ConfigureAwait(true))!.Value;
        uint version = await UploadOrganizationLogoTests.VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Delete, $"/api/organizations/{seeded.Organization.Id}/logo", ifMatch: UploadOrganizationLogoTests.Header(version)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null(await UploadOrganizationLogoTests.LogoVersionAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
        Assert.Equal(1, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.OrganizationLogoRemoved, cancellationToken).ConfigureAwait(true));
        ObjectStorage storage = StorageTestSupport.Create(fixture);
        await Eventually.HoldsAsync(async () => await storage.OpenReadAsync(OrganizationLogo.ObjectKey(seeded.Organization.Id, logo), cancellationToken).ConfigureAwait(false) is null, "the logo object is deleted").ConfigureAwait(true);
    }

    [Fact]
    public async Task RemovingWhenThereIsNoLogoSucceedsWithoutAnAuditEntry()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "remove-none@example.test", seeded.Organization.Id).ConfigureAwait(true);
        uint version = await UploadOrganizationLogoTests.VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Delete, $"/api/organizations/{seeded.Organization.Id}/logo", ifMatch: UploadOrganizationLogoTests.Header(version)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.OrganizationLogoRemoved, TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task AStaleVersionAnswers412AMemberGets403AndStrangersGet404()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "remove-stale@example.test", seeded.Organization.Id).ConfigureAwait(true);
        using SeededAccount member = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "remove-member@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount stranger = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "remove-stranger@example.test", organizationId: null).ConfigureAwait(true);
        string path = $"/api/organizations/{seeded.Organization.Id}/logo";

        using HttpResponseMessage stale = await administrator.Session.RequestAsync(HttpMethod.Delete, path, ifMatch: "1").ConfigureAwait(true);
        using HttpResponseMessage asMember = await member.Session.RequestAsync(HttpMethod.Delete, path, ifMatch: "1").ConfigureAwait(true);
        using HttpResponseMessage asStranger = await stranger.Session.RequestAsync(HttpMethod.Delete, path, ifMatch: "1").ConfigureAwait(true);

        using JsonDocument mismatch = await ProblemAssert.HoldsAsync(stale, HttpStatusCode.PreconditionFailed, "organization.versionMismatch").ConfigureAwait(true);
        using JsonDocument forbidden = await ProblemAssert.HoldsAsync(asMember, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument notFound = await ProblemAssert.HoldsAsync(asStranger, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task ASuspendedOrganizationAnswers404()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "remove-suspended@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.RequestAsync(HttpMethod.Delete, $"/api/organizations/{seeded.Organization.Id}/logo", ifMatch: "1").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
    }
}