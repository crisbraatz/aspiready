using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Organizations.ListPlatformOrganizationInvitations;

[Trait("Category", "Integration")]
public sealed class ListPlatformOrganizationInvitationsTests : IAsyncLifetime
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
    public async Task ListsPendingMemberInvitationsNewestFirstWithTheExpiredFlagForASuspendedOrganization()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        _ = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "old@example.test", validity: TimeSpan.FromMinutes(1)).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(2));
        _ = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "accepted@example.test", state: InvitationState.Accepted).ConfigureAwait(true);
        SeededInvitation fresh = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "fresh@example.test", MembershipRole.Administrator).ConfigureAwait(true);
        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "platform-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await platform.Session.GetAsync($"/api/platform/organizations/{scenario.OrganizationId}/invitations").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(2, body.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(["fresh@example.test", "old@example.test"], items.Select(item => item.GetProperty("email").GetString()), StringComparer.Ordinal);
        Assert.Equal(fresh.Invitation.Id, items[0].GetProperty("invitationId").GetGuid());
        Assert.Equal("administrator", items[0].GetProperty("role").GetString());
        Assert.Equal([false, true], items.Select(item => item.GetProperty("expired").GetBoolean()));
    }

    [Fact]
    public async Task PagesTwentyAtATimeAndAPageBeyondTheLastReturnsTheLastOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);

        for (int index = 0; index < 22; index++)
        {
            _ = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, $"person{index:D2}@example.test").ConfigureAwait(true);
            fixture.Time.Advance(TimeSpan.FromSeconds(1));
        }

        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "platform-admin@example.test").ConfigureAwait(true);
        string path = $"/api/platform/organizations/{scenario.OrganizationId}/invitations";

        using HttpResponseMessage first = await platform.Session.GetAsync(path).ConfigureAwait(true);
        using HttpResponseMessage beyond = await platform.Session.GetAsync($"{path}?page=7").ConfigureAwait(true);
        using JsonDocument firstBody = JsonDocument.Parse(await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using JsonDocument beyondBody = JsonDocument.Parse(await beyond.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(22, firstBody.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(20, firstBody.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(2, beyondBody.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(2, beyondBody.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task AnUnknownOrganizationIsNotFoundAndANonAdministratorIsForbidden()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "platform-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage unknown = await platform.Session.GetAsync($"/api/platform/organizations/{Guid.CreateVersion7()}/invitations").ConfigureAwait(true);
        using HttpResponseMessage forbidden = await scenario.Administrator.Session.GetAsync($"/api/platform/organizations/{scenario.OrganizationId}/invitations").ConfigureAwait(true);

        using JsonDocument notFound = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument denied = await ProblemAssert.HoldsAsync(forbidden, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
    }
}