using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Listing.ListMyOrganizations;

[Trait("Category", "Integration")]
public sealed class ListMyOrganizationsTests : IAsyncLifetime
{
    private const string Path = "/api/organizations";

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
    public async Task ItListsEveryActiveMembershipOldestFirstWithTheRole()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization oldest = await OrganizationSeed.SeedAsync(fixture, "Oldest", "a@example.test", provisioned: true).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        SeededOrganization newest = await OrganizationSeed.SeedAsync(fixture, "Newest", "b@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        SeededOrganization asMember = await OrganizationSeed.SeedAsync(fixture, "Member only", "c@example.test").ConfigureAwait(true);
        _ = await OrganizationSeed.SeedAsync(fixture, "Foreign", "d@example.test").ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "list-mine@example.test", newest.Organization.Id).ConfigureAwait(true);
        await GrantAsync(fixture, account.AccountId, oldest.Organization.Id, MembershipRole.Administrator).ConfigureAwait(true);
        await GrantAsync(fixture, account.AccountId, asMember.Organization.Id, MembershipRole.Member).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.GetAsync(Path).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];
        Assert.Equal([oldest.Organization.Id, newest.Organization.Id, asMember.Organization.Id], items.Select(item => item.GetProperty("organizationId").GetGuid()));
        Assert.Equal("administrator", items[0].GetProperty("role").GetString());
        Assert.Equal("administrator", items[1].GetProperty("role").GetString());
        Assert.Equal("member", items[2].GetProperty("role").GetString());
        Assert.Equal("Oldest", items[0].GetProperty("name").GetString());
        Assert.Equal("needsConfiguration", items[0].GetProperty("status").GetString());
        Assert.True(items[0].GetProperty("needsConfiguration").GetBoolean());
        Assert.True(items[0].GetProperty("ready").GetBoolean());
        Assert.Equal("active", items[1].GetProperty("status").GetString());
        Assert.False(items[1].GetProperty("needsConfiguration").GetBoolean());
        Assert.False(items[1].GetProperty("ready").GetBoolean());
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("logoVersion").ValueKind);
    }

    [Theory]
    [InlineData(MembershipStatus.Blocked)]
    [InlineData(MembershipStatus.Removed)]
    public async Task ABlockedOrRemovedMembershipDisappearsFromTheList(MembershipStatus status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization kept = await OrganizationSeed.SeedAsync(fixture, "Kept", "a@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededOrganization lost = await OrganizationSeed.SeedAsync(fixture, "Lost", "b@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "list-lost@example.test", kept.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        await OrganizationMembershipSeed.AddAsync(fixture, account.AccountId, lost.Organization.Id, MembershipRole.Administrator, status).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.GetAsync(Path).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal([kept.Organization.Id], body.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("organizationId").GetGuid()));
    }

    [Fact]
    public async Task AnAccountWithoutOrganizationsGetsAnEmptyList()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await OrganizationSeed.SeedAsync(fixture, "Foreign", "d@example.test").ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "list-none@example.test", organizationId: null, platformAdministrator: true).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.GetAsync(Path).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(body.RootElement.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task WithoutASessionItAnswers401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync(Path).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task GrantAsync(IntegrationFixture fixture, Guid accountId, Guid organizationId, MembershipRole role)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Memberships.Add(new Membership
            {
                AccountId = accountId,
                OrganizationId = organizationId,
                Role = role,
                Status = MembershipStatus.Active,
                CreatedAt = fixture.Time.GetUtcNow(),
                JoinedAt = fixture.Time.GetUtcNow(),
            });
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}