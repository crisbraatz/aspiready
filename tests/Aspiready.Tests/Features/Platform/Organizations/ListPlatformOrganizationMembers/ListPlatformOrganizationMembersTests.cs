using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Organizations.ListPlatformOrganizationMembers;

[Trait("Category", "Integration")]
public sealed class ListPlatformOrganizationMembersTests : IAsyncLifetime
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
    public async Task ListsActiveAndBlockedMembersByNameWithRoleAndStatusAndSkipsRemovedOnes()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        _ = await scenario.AddMemberAsync("bruno@example.test", "Bruno Blocked", MembershipRole.Member, MembershipStatus.Blocked).ConfigureAwait(true);
        _ = await scenario.AddMemberAsync("rita@example.test", "Rita Removed", MembershipRole.Member, MembershipStatus.Removed).ConfigureAwait(true);
        _ = await scenario.AddMemberAsync("carla@example.test", "Carla Member").ConfigureAwait(true);
        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "platform-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await platform.Session.GetAsync($"/api/platform/organizations/{scenario.OrganizationId}/members").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(3, body.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(20, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(["Ana Administrator", "Bruno Blocked", "Carla Member"], items.Select(item => item.GetProperty("name").GetString()), StringComparer.Ordinal);
        Assert.Equal(["administrator", "member", "member"], items.Select(item => item.GetProperty("role").GetString()), StringComparer.Ordinal);
        Assert.Equal(["active", "blocked", "active"], items.Select(item => item.GetProperty("status").GetString()), StringComparer.Ordinal);
        Assert.Equal("bruno@example.test", items[1].GetProperty("email").GetString());
    }

    [Fact]
    public async Task PagesTwentyAtATimeAndAPageBeyondTheLastReturnsTheLastOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        await OrganizationMembershipSeed.AddManyAsync(fixture, scenario.OrganizationId, 24, "Zed").ConfigureAwait(true);
        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "platform-admin@example.test").ConfigureAwait(true);
        string path = $"/api/platform/organizations/{scenario.OrganizationId}/members";

        using HttpResponseMessage first = await platform.Session.GetAsync(path).ConfigureAwait(true);
        using HttpResponseMessage beyond = await platform.Session.GetAsync($"{path}?page=9").ConfigureAwait(true);
        using JsonDocument firstBody = JsonDocument.Parse(await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using JsonDocument beyondBody = JsonDocument.Parse(await beyond.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(25, firstBody.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(20, firstBody.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(2, beyondBody.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(5, beyondBody.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task AnUnknownOrganizationIsNotFoundAndANonAdministratorIsForbidden()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "platform-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage unknown = await platform.Session.GetAsync($"/api/platform/organizations/{Guid.CreateVersion7()}/members").ConfigureAwait(true);
        using HttpResponseMessage forbidden = await scenario.Administrator.Session.GetAsync($"/api/platform/organizations/{scenario.OrganizationId}/members").ConfigureAwait(true);

        using JsonDocument notFound = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument denied = await ProblemAssert.HoldsAsync(forbidden, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
    }
}