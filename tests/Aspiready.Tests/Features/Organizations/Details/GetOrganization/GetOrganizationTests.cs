using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Details.GetOrganization;

[Trait("Category", "Integration")]
public sealed class GetOrganizationTests : IAsyncLifetime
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
    public async Task AnAdministratorReadsTheOrganizationWithItsVersion()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "details-admin@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync(Path(seeded.Organization.Id)).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(seeded.Organization.Id, body.RootElement.GetProperty("organizationId").GetGuid());
        Assert.Equal("Acme", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("active", body.RootElement.GetProperty("status").GetString());
        Assert.True(body.RootElement.GetProperty("ready").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("logoVersion").ValueKind);
        Assert.True(body.RootElement.GetProperty("version").GetUInt32() > 0);
    }

    [Fact]
    public async Task AMemberGets403AndStrangersAndPlatformAdministratorsGet404LikeAnUnknownId()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount member = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "details-member@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount stranger = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "details-stranger@example.test", organizationId: null).ConfigureAwait(true);
        using SeededAccount platformAdministrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "details-platform@example.test", organizationId: null, platformAdministrator: true).ConfigureAwait(true);

        using HttpResponseMessage asMember = await member.Session.GetAsync(Path(seeded.Organization.Id)).ConfigureAwait(true);
        using HttpResponseMessage asStranger = await stranger.Session.GetAsync(Path(seeded.Organization.Id)).ConfigureAwait(true);
        using HttpResponseMessage asPlatform = await platformAdministrator.Session.GetAsync(Path(seeded.Organization.Id)).ConfigureAwait(true);
        using HttpResponseMessage unknown = await stranger.Session.GetAsync(Path(Guid.NewGuid())).ConfigureAwait(true);

        using JsonDocument forbidden = await ProblemAssert.HoldsAsync(asMember, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument notFound = await ProblemAssert.HoldsAsync(asStranger, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument platformNotFound = await ProblemAssert.HoldsAsync(asPlatform, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument unknownNotFound = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task WithoutASessionItAnswers401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync(Path(Guid.NewGuid())).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static string Path(Guid organizationId)
    {
        return $"/api/organizations/{organizationId}";
    }
}