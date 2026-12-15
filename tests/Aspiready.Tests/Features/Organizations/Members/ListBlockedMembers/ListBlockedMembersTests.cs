using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Members.ListBlockedMembers;

[Trait("Category", "Integration")]
public sealed class ListBlockedMembersTests : IAsyncLifetime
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
    public async Task AnAdministratorListsOnlyBlockedMembersByName()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "admin@example.test", seeded.Organization.Id).ConfigureAwait(true);
        Guid zoe = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "zoe@example.test", "Zoe Blocked", seeded.Organization.Id, status: MembershipStatus.Blocked).ConfigureAwait(true);
        Guid eva = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "eva@example.test", "Eva Blocked", seeded.Organization.Id, status: MembershipStatus.Blocked).ConfigureAwait(true);
        _ = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "active@example.test", "Ana Active", seeded.Organization.Id).ConfigureAwait(true);
        _ = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "removed@example.test", "Rui Removed", seeded.Organization.Id, status: MembershipStatus.Removed).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/blocked-members").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal([eva, zoe], body.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("accountId").GetGuid()));
        Assert.Equal(2, body.RootElement.GetProperty("total").GetInt32());
        Assert.Equal("administrator", body.RootElement.GetProperty("viewerRole").GetString());
    }

    [Fact]
    public async Task AMemberGetsForbiddenAndNeverSeesBlockedMembers()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount member = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "member@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        _ = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "blocked@example.test", "Eva Blocked", seeded.Organization.Id, status: MembershipStatus.Blocked).ConfigureAwait(true);

        using HttpResponseMessage response = await member.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/blocked-members").ConfigureAwait(true);
        string text = await ProblemAssert.BodyWithoutTraceAsync(response).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("authorization.forbidden", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Eva", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(MembershipStatus.Blocked)]
    [InlineData(MembershipStatus.Removed)]
    public async Task ABlockedOrRemovedAdministratorGetsNotFound(MembershipStatus status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount caller = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "caller@example.test", seeded.Organization.Id, status: status).ConfigureAwait(true);

        using HttpResponseMessage response = await caller.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/blocked-members").ConfigureAwait(true);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ASuspendedOrganizationAnswersNotFoundToItsAdministrator()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Suspended).ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "admin@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/blocked-members").ConfigureAwait(true);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task WithoutASessionItAnswers401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync($"/api/organizations/{Guid.CreateVersion7()}/blocked-members").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AHugePageNumberAnswersAnEmptyPageInsteadOfFailing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "admin@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/blocked-members?page=2147483647").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task EachBlockedMemberCarriesThePhotoVersionOrNull()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-blocked-viewer@example.test", seeded.Organization.Id).ConfigureAwait(true);
        Guid blocked = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "photo-blocked-one@example.test", "Bia Blocked", seeded.Organization.Id, status: MembershipStatus.Blocked).ConfigureAwait(true);
        Guid photo = await AccountPhotoSeed.SetAsync(fixture, blocked).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/blocked-members").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(photo, Assert.Single(body.RootElement.GetProperty("items").EnumerateArray()).GetProperty("photoVersion").GetGuid());
    }
}