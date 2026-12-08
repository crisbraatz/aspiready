using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Organizations.ListPlatformOrganizations;

[Trait("Category", "Integration")]
public sealed class ListPlatformOrganizationsTests : IAsyncLifetime
{
    private const string Path = "/api/platform/organizations";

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
    public async Task ListsNewestFirstWithDerivedStatusResponsibleAndDatabaseName()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization active = await OrganizationSeed.SeedAsync(fixture, "Active Co", "active@example.test", state: InvitationState.Accepted, provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        SeededOrganization configuring = await OrganizationSeed.SeedAsync(fixture, "Configuring Co", "configuring@example.test", provisioned: true).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        SeededOrganization preparing = await OrganizationSeed.SeedAsync(fixture, "Preparing Co", "preparing@example.test").ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "list-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync(Path).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];

        Assert.Equal(3, body.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(50, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.False(body.RootElement.GetProperty("allowMultiple").GetBoolean());
        Assert.Equal([preparing.Organization.Id, configuring.Organization.Id, active.Organization.Id], items.Select(item => item.GetProperty("organizationId").GetGuid()));
        Assert.Equal(["preparing", "needsConfiguration", "active"], items.Select(item => item.GetProperty("status").GetString()), StringComparer.Ordinal);
        Assert.Equal(["preparing@example.test", "configuring@example.test", null], items.Select(item => item.GetProperty("responsibleEmail").GetString()), StringComparer.Ordinal);
        Assert.Equal([true, true, false], items.Select(item => item.GetProperty("invitationManageable").GetBoolean()));
        Assert.Equal($"org_{preparing.Organization.Id:N}", items[0].GetProperty("databaseName").GetString());
        Assert.Equal("Preparing Co", items[0].GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("logoVersion").ValueKind);
    }

    [Fact]
    public async Task ASuspendedOrganizationIsListedAsSuspendedAndItsInvitationIsNotManageable()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization suspended = await OrganizationSeed.SeedAsync(fixture, "Suspended Co", "suspended@example.test", provisioned: true, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        _ = await OrganizationSeed.SeedAsync(fixture, "Unprovisioned Suspended Co", "unprovisioned@example.test", status: OrganizationStatus.Suspended).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "list-suspended@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync(Path).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];

        Assert.Equal(["suspended", "suspended"], items.Select(item => item.GetProperty("status").GetString()), StringComparer.Ordinal);
        Assert.Equal([false, false], items.Select(item => item.GetProperty("invitationManageable").GetBoolean()));
        Assert.Contains(items, item => item.GetProperty("organizationId").GetGuid() == suspended.Organization.Id);
    }

    [Fact]
    public async Task TheResponsibleDisappearsOnceTheInvitationIsCancelledOrExpired()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization cancelled = await OrganizationSeed.SeedAsync(fixture, "Cancelled Co", "cancelled@example.test", state: InvitationState.Revoked, provisioned: true).ConfigureAwait(true);
        SeededOrganization expired = await OrganizationSeed.SeedAsync(fixture, "Expired Co", "expired@example.test", provisioned: true, validity: TimeSpan.FromMinutes(5)).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromHours(1));
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "list-expired-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync(Path).ConfigureAwait(true);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];

        Assert.Equal(2, items.Length);
        Assert.All(items, item => Assert.Equal(JsonValueKind.Null, item.GetProperty("responsibleEmail").ValueKind));
        Assert.All(items, item => Assert.True(item.GetProperty("invitationManageable").GetBoolean()));
        Assert.Contains(items, item => item.GetProperty("organizationId").GetGuid() == cancelled.Organization.Id);
        Assert.Contains(items, item => item.GetProperty("organizationId").GetGuid() == expired.Organization.Id);
    }

    [Fact]
    public async Task PagingIsBoundedAndKeepsTheOrderAcrossPages()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        List<Guid> newestFirst = [];

        for (int index = 0; index < 3; index++)
        {
            SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, $"Paged {index}", $"paged{index}@example.test", provisioned: true).ConfigureAwait(true);
            newestFirst.Insert(0, seeded.Organization.Id);
            fixture.Time.Advance(TimeSpan.FromMinutes(1));
        }

        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "paging-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage secondPage = await administrator.Session.GetAsync($"{Path}?page=2&pageSize=2").ConfigureAwait(true);
        using HttpResponseMessage clamped = await administrator.Session.GetAsync($"{Path}?page=0&pageSize=1000").ConfigureAwait(true);

        using JsonDocument second = JsonDocument.Parse(await secondPage.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using JsonDocument bounded = JsonDocument.Parse(await clamped.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(newestFirst[2], Assert.Single(second.RootElement.GetProperty("items").EnumerateArray()).GetProperty("organizationId").GetGuid());
        Assert.Equal(2, second.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(2, second.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(3, second.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(1, bounded.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(100, bounded.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(3, bounded.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task AllowMultipleFollowsTheSetting()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["Organizations:AllowMultiple"] = "true" });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "allow-multiple-admin@example.test").ConfigureAwait(true);

            using HttpResponseMessage response = await administrator.Session.GetAsync(Path).ConfigureAwait(true);

            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

            Assert.True(body.RootElement.GetProperty("allowMultiple").GetBoolean());
        }
    }

    [Fact]
    public async Task ANonAdministratorGets403AndAnAnonymousRequestGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await OrganizationSeed.SeedAsync(fixture, "Hidden Co", "hidden@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount person = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "list-person@example.test", platformAdministrator: false).ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage forbidden = await person.Session.GetAsync(Path).ConfigureAwait(true);
        using HttpResponseMessage unauthenticated = await anonymous.GetAsync(Path).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(forbidden, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        Assert.DoesNotContain("Hidden", await forbidden.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
    }
}