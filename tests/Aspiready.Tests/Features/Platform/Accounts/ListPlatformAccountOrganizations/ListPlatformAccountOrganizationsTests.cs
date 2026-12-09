using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Accounts.ListPlatformAccountOrganizations;

[Trait("Category", "Integration")]
public sealed class ListPlatformAccountOrganizationsTests : IAsyncLifetime
{
    private const string Path = "/api/platform/accounts";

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
    public async Task ListsActiveAndBlockedMembershipsByOrganizationNameWithRoleAndBothStatuses()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization acme = await OrganizationSeed.SeedAsync(fixture, "Acme Ltd", "acme@example.test", state: Core.Features.Invitations.InvitationState.Accepted, provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededOrganization beta = await OrganizationSeed.SeedAsync(fixture, "Beta Co", "beta@example.test", provisioned: true, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        SeededOrganization preparing = await OrganizationSeed.SeedAsync(fixture, "Gamma Prep", "gamma@example.test").ConfigureAwait(true);
        SeededOrganization removed = await OrganizationSeed.SeedAsync(fixture, "Delta Removed", "delta@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "orgs-admin@example.test").ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "member@example.test", "Member Person").ConfigureAwait(true);
        await OrganizationMembershipSeed.AddAsync(fixture, target, acme.Organization.Id, MembershipRole.Administrator).ConfigureAwait(true);
        await OrganizationMembershipSeed.AddAsync(fixture, target, beta.Organization.Id, MembershipRole.Member, MembershipStatus.Blocked).ConfigureAwait(true);
        await OrganizationMembershipSeed.AddAsync(fixture, target, preparing.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        await OrganizationMembershipSeed.AddAsync(fixture, target, removed.Organization.Id, MembershipRole.Member, MembershipStatus.Removed).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync($"{Path}/{target}/organizations").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using JsonDocument body = await ReadAsync(response).ConfigureAwait(true);
        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];

        Assert.Equal([acme.Organization.Id, beta.Organization.Id, preparing.Organization.Id], items.Select(item => item.GetProperty("organizationId").GetGuid()));
        Assert.Equal(["Acme Ltd", "Beta Co", "Gamma Prep"], items.Select(item => item.GetProperty("name").GetString()), StringComparer.Ordinal);
        Assert.Equal(["administrator", "member", "member"], items.Select(item => item.GetProperty("role").GetString()), StringComparer.Ordinal);
        Assert.Equal(["active", "blocked", "active"], items.Select(item => item.GetProperty("membershipStatus").GetString()), StringComparer.Ordinal);
        Assert.Equal(["active", "suspended", "preparing"], items.Select(item => item.GetProperty("organizationStatus").GetString()), StringComparer.Ordinal);
        Assert.Equal(3, body.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(20, body.RootElement.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task OrganizationsWithoutANameComeLastAndPagesHoldTwentyWithTheLastClamped()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "paged-orgs-admin@example.test").ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "paged-member@example.test", "Paged Member").ConfigureAwait(true);
        SeededOrganization unnamed = await OrganizationSeed.SeedAsync(fixture, "placeholder", "unnamed@example.test").ConfigureAwait(true);
        await OrganizationSeed.ClearNameAsync(fixture, unnamed.Organization.Id).ConfigureAwait(true);
        await OrganizationMembershipSeed.AddAsync(fixture, target, unnamed.Organization.Id, MembershipRole.Administrator).ConfigureAwait(true);

        for (int index = 0; index < 20; index++)
        {
            SeededOrganization named = await OrganizationSeed.SeedAsync(fixture, $"Org {index:D2}", $"org{index:D2}@example.test").ConfigureAwait(true);
            await OrganizationMembershipSeed.AddAsync(fixture, target, named.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        }

        using HttpResponseMessage first = await administrator.Session.GetAsync($"{Path}/{target}/organizations").ConfigureAwait(true);
        using HttpResponseMessage beyond = await administrator.Session.GetAsync($"{Path}/{target}/organizations?page=7").ConfigureAwait(true);

        using JsonDocument firstPage = await ReadAsync(first).ConfigureAwait(true);
        using JsonDocument lastPage = await ReadAsync(beyond).ConfigureAwait(true);
        JsonElement only = Assert.Single(lastPage.RootElement.GetProperty("items").EnumerateArray());

        Assert.Equal(20, firstPage.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(21, firstPage.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(2, lastPage.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(unnamed.Organization.Id, only.GetProperty("organizationId").GetGuid());
        Assert.Equal(JsonValueKind.Null, only.GetProperty("name").ValueKind);
    }

    [Fact]
    public async Task AnAccountWithoutMembershipsHasAnEmptyListAndAnUnknownAccountIsNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "empty-orgs-admin@example.test").ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "loner@example.test", "Loner").ConfigureAwait(true);

        using HttpResponseMessage empty = await administrator.Session.GetAsync($"{Path}/{target}/organizations").ConfigureAwait(true);
        using HttpResponseMessage unknown = await administrator.Session.GetAsync($"{Path}/{Guid.CreateVersion7()}/organizations").ConfigureAwait(true);

        using JsonDocument body = await ReadAsync(empty).ConfigureAwait(true);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(0, body.RootElement.GetProperty("total").GetInt32());
        using JsonDocument problem = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task OnlyAnActivePlatformAdministratorCanList()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount member = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "orgs-member@example.test", platformAdministrator: false).ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage forbidden = await member.Session.GetAsync($"{Path}/{member.AccountId}/organizations").ConfigureAwait(true);
        using HttpResponseMessage unauthenticated = await anonymous.GetAsync($"{Path}/{member.AccountId}/organizations").ConfigureAwait(true);

        using JsonDocument forbiddenProblem = await ProblemAssert.HoldsAsync(forbidden, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument unauthenticatedProblem = await ProblemAssert.HoldsAsync(unauthenticated, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    private static async Task<JsonDocument> ReadAsync(HttpResponseMessage response)
    {
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));
    }
}