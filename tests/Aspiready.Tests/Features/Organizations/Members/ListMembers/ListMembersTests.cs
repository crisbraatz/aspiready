using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Members.ListMembers;

[Trait("Category", "Integration")]
public sealed class ListMembersTests : IAsyncLifetime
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
    public async Task AMemberListsOnlyActiveMembersByNameWithTheirOwnRowMarked()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        Guid organizationId = seeded.Organization.Id;
        using SeededAccount viewer = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "viewer@example.test", organizationId, MembershipRole.Member, name: "Mia Viewer").ConfigureAwait(true);
        Guid ana = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "ana@example.test", "Ana Barros", organizationId, MembershipRole.Administrator).ConfigureAwait(true);
        _ = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "blocked@example.test", "Bia Blocked", organizationId, status: MembershipStatus.Blocked).ConfigureAwait(true);
        _ = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "removed@example.test", "Rui Removed", organizationId, status: MembershipStatus.Removed).ConfigureAwait(true);

        using HttpResponseMessage response = await viewer.Session.GetAsync($"/api/organizations/{organizationId}/members").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];
        Assert.Equal(2, items.Length);
        Assert.Equal(ana, items[0].GetProperty("accountId").GetGuid());
        Assert.Equal("Ana Barros", items[0].GetProperty("name").GetString());
        Assert.Equal("ana@example.test", items[0].GetProperty("email").GetString());
        Assert.False(items[0].GetProperty("isSelf").GetBoolean());
        Assert.Equal(viewer.AccountId, items[1].GetProperty("accountId").GetGuid());
        Assert.True(items[1].GetProperty("isSelf").GetBoolean());
        Assert.Equal(2, body.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(20, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal("member", body.RootElement.GetProperty("viewerRole").GetString());
        Assert.False(items[0].TryGetProperty("role", out JsonElement _));
        Assert.False(items[0].TryGetProperty("status", out JsonElement _));
    }

    [Fact]
    public async Task AnAdministratorSeesTheirRoleAndEqualNamesKeepAStableOrder()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount viewer = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "admin@example.test", seeded.Organization.Id, name: "Same Name").ConfigureAwait(true);
        Guid second = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "second@example.test", "Same Name", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await viewer.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Guid[] expected = [.. new[] { viewer.AccountId, second }.Order()];
        Assert.Equal("administrator", body.RootElement.GetProperty("viewerRole").GetString());
        Assert.Equal(expected, body.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("accountId").GetGuid()));
    }

    [Fact]
    public async Task ThePagesHoldTwentyMembersAndPageNumbersBelowOneCountAsTheFirst()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount viewer = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "viewer@example.test", seeded.Organization.Id, MembershipRole.Member, name: "Aaa Viewer").ConfigureAwait(true);
        await OrganizationMembershipSeed.AddManyAsync(fixture, seeded.Organization.Id, 20, "Person").ConfigureAwait(true);

        using HttpResponseMessage first = await viewer.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members?page=1").ConfigureAwait(true);
        using HttpResponseMessage second = await viewer.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members?page=2").ConfigureAwait(true);
        using HttpResponseMessage zero = await viewer.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members?page=0").ConfigureAwait(true);
        using JsonDocument firstBody = JsonDocument.Parse(await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using JsonDocument secondBody = JsonDocument.Parse(await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using JsonDocument zeroBody = JsonDocument.Parse(await zero.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(21, firstBody.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(20, firstBody.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal("Aaa Viewer", firstBody.RootElement.GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal(1, secondBody.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal("Person 019", secondBody.RootElement.GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal(2, secondBody.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(1, zeroBody.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(20, zeroBody.RootElement.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("outsider")]
    [InlineData("blocked")]
    [InlineData("removed")]
    [InlineData("platform")]
    [InlineData("suspended")]
    [InlineData("needsConfiguration")]
    [InlineData("unknown")]
    public async Task EveryoneWithoutActiveAccessGetsTheSameNotFound(string caller)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        OrganizationStatus status = caller switch
        {
            "suspended" => OrganizationStatus.Suspended,
            "needsConfiguration" => OrganizationStatus.NeedsConfiguration,
            _ => OrganizationStatus.Active,
        };
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: status).ConfigureAwait(true);
        MembershipStatus membershipStatus = caller switch
        {
            "blocked" => MembershipStatus.Blocked,
            "removed" => MembershipStatus.Removed,
            _ => MembershipStatus.Active,
        };
        Guid? membershipOrganization = caller is "outsider" or "platform" or "unknown" ? null : seeded.Organization.Id;
        using SeededAccount account = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "caller@example.test", membershipOrganization, platformAdministrator: string.Equals(caller, "platform", StringComparison.Ordinal), status: membershipStatus).ConfigureAwait(true);
        Guid requested = string.Equals(caller, "unknown", StringComparison.Ordinal) ? Guid.CreateVersion7() : seeded.Organization.Id;

        using HttpResponseMessage response = await account.Session.GetAsync($"/api/organizations/{requested}/members").ConfigureAwait(true);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using HttpResponseMessage unknown = await account.Session.GetAsync($"/api/organizations/{Guid.CreateVersion7()}/members").ConfigureAwait(true);

        Assert.Equal(await ProblemAssert.BodyWithoutTraceAsync(unknown).ConfigureAwait(true), await ProblemAssert.BodyWithoutTraceAsync(response).ConfigureAwait(true));
    }

    [Fact]
    public async Task WithoutASessionItAnswers401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync($"/api/organizations/{Guid.CreateVersion7()}/members").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AHugePageNumberAnswersAnEmptyPageInsteadOfFailing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount viewer = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "viewer@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);

        using HttpResponseMessage response = await viewer.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members?page=2147483647").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(1, body.RootElement.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task EachMemberCarriesThePhotoVersionOrNull()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount viewer = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-viewer@example.test", seeded.Organization.Id, MembershipRole.Member, name: "Zoe Viewer").ConfigureAwait(true);
        Guid ana = await OrganizationMembershipSeed.AddMemberAsync(fixture, api, "photo-ana@example.test", "Ana Barros", seeded.Organization.Id).ConfigureAwait(true);
        Guid photo = await AccountPhotoSeed.SetAsync(fixture, ana).ConfigureAwait(true);

        using HttpResponseMessage response = await viewer.Session.GetAsync($"/api/organizations/{seeded.Organization.Id}/members").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];
        Assert.Equal(photo, items[0].GetProperty("photoVersion").GetGuid());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("photoVersion").ValueKind);
    }
}