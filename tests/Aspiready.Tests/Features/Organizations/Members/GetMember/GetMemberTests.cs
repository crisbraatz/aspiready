using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Members.GetMember;

[Trait("Category", "Integration")]
public sealed class GetMemberTests : IAsyncLifetime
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
    public async Task AMemberOpensTheDetailOfAnActiveMember()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount viewer = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "viewer@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        Guid target = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "carla@example.test", "Carla Dias", seeded.Organization.Id, MembershipRole.Administrator).ConfigureAwait(true);

        using HttpResponseMessage response = await viewer.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members/{target}").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(target, body.RootElement.GetProperty("accountId").GetGuid());
        Assert.Equal("Carla Dias", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("carla@example.test", body.RootElement.GetProperty("email").GetString());
        Assert.Equal("administrator", body.RootElement.GetProperty("role").GetString());
        Assert.Equal("active", body.RootElement.GetProperty("status").GetString());
        Assert.Equal(fixture.Time.GetStorableUtcNow(), body.RootElement.GetProperty("joinedAt").GetDateTimeOffset());
        Assert.False(body.RootElement.GetProperty("isSelf").GetBoolean());
        Assert.Equal("member", body.RootElement.GetProperty("viewerRole").GetString());
        Assert.True(body.RootElement.GetProperty("version").GetUInt32() > 0);
    }

    [Fact]
    public async Task TheOwnDetailIsMarkedAsSelf()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount viewer = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "admin@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await viewer.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members/{viewer.AccountId}").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.True(body.RootElement.GetProperty("isSelf").GetBoolean());
        Assert.Equal("administrator", body.RootElement.GetProperty("viewerRole").GetString());
    }

    [Fact]
    public async Task AnAdministratorOpensABlockedMemberButAMemberDoesNot()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "admin@example.test", seeded.Organization.Id).ConfigureAwait(true);
        using SeededAccount member = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "member@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        Guid blocked = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "blocked@example.test", "Eva Fontes", seeded.Organization.Id, status: MembershipStatus.Blocked).ConfigureAwait(true);

        using HttpResponseMessage asAdministrator = await administrator.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members/{blocked}").ConfigureAwait(true);
        using HttpResponseMessage asMember = await member.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members/{blocked}").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await asAdministrator.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using JsonDocument problem = await ProblemAssert.HoldsAsync(asMember, HttpStatusCode.NotFound, "membership.notFound").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, asAdministrator.StatusCode);
        Assert.Equal("blocked", body.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task ARemovedForeignOrUnknownMemberIsNotFoundForEveryone()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededOrganization other = await OrganizationSeed.SeedAsync(fixture, "Other", "other@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "admin@example.test", seeded.Organization.Id).ConfigureAwait(true);
        Guid removed = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "removed@example.test", "Rui Removed", seeded.Organization.Id, status: MembershipStatus.Removed).ConfigureAwait(true);
        Guid foreign = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "foreign@example.test", "Fabio Foreign", other.Organization.Id).ConfigureAwait(true);

        foreach (Guid accountId in new[] { removed, foreign, Guid.CreateVersion7() })
        {
            using HttpResponseMessage response = await administrator.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members/{accountId}").ConfigureAwait(true);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "membership.notFound").ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task AnOutsiderGetsOrganizationNotFoundEvenForAnExistingMember()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededOrganization own = await OrganizationSeed.SeedAsync(fixture, "Own", "own@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount outsider = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "outsider@example.test", own.Organization.Id).ConfigureAwait(true);
        Guid target = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "carla@example.test", "Carla Dias", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await outsider.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members/{target}").ConfigureAwait(true);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task WithoutASessionItAnswers401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync($"/api/organizations/{Guid.CreateVersion7()}/members/{Guid.CreateVersion7()}").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TheDetailCarriesThePhotoVersionOrNull()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount viewer = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-detail-viewer@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        Guid withPhoto = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "photo-detail-with@example.test", "With Photo", seeded.Organization.Id).ConfigureAwait(true);
        Guid without = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "photo-detail-without@example.test", "Without Photo", seeded.Organization.Id).ConfigureAwait(true);
        Guid photo = await AccountPhotoSeed.SetAsync(fixture, withPhoto).ConfigureAwait(true);

        using HttpResponseMessage first = await viewer.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members/{withPhoto}").ConfigureAwait(true);
        using HttpResponseMessage second = await viewer.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members/{without}").ConfigureAwait(true);
        using JsonDocument firstBody = JsonDocument.Parse(await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using JsonDocument secondBody = JsonDocument.Parse(await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(photo, firstBody.RootElement.GetProperty("photoVersion").GetGuid());
        Assert.Equal(JsonValueKind.Null, secondBody.RootElement.GetProperty("photoVersion").ValueKind);
    }
}