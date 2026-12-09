using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Invitations.MemberInvitations.ListPendingMemberInvitations;

[Trait("Category", "Integration")]
public sealed class ListPendingMemberInvitationsTests : IAsyncLifetime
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
    public async Task ItListsPendingInvitationsNewestFirstKeepingExpiredOnesMarkedAndHidingTheRest()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededInvitation expired = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "expired@example.test", validity: TimeSpan.FromHours(-1)).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        _ = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "accepted@example.test", state: InvitationState.Accepted).ConfigureAwait(true);
        _ = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "revoked@example.test", state: InvitationState.Revoked).ConfigureAwait(true);
        _ = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "marked@example.test", state: InvitationState.Expired).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        SeededInvitation unsent = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "unsent@example.test", MembershipRole.Administrator, sent: false).ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.GetAsync(scenario.InvitationsPath).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];
        Assert.Equal([unsent.Invitation.Id, expired.Invitation.Id], items.Select(item => item.GetProperty("invitationId").GetGuid()));
        Assert.Equal("unsent@example.test", items[0].GetProperty("email").GetString());
        Assert.Equal("administrator", items[0].GetProperty("role").GetString());
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("sentAt").ValueKind);
        Assert.False(items[0].GetProperty("expired").GetBoolean());
        Assert.Equal("member", items[1].GetProperty("role").GetString());
        Assert.True(items[1].GetProperty("expired").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, items[1].GetProperty("sentAt").ValueKind);
        Assert.Equal(2, body.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(20, body.RootElement.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task TheListIsPagedByTwenty()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);

        for (int index = 0; index < 21; index++)
        {
            _ = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, $"person{index:D2}@example.test").ConfigureAwait(true);
            fixture.Time.Advance(TimeSpan.FromSeconds(1));
        }

        using HttpResponseMessage first = await scenario.Administrator.Session.GetAsync(scenario.InvitationsPath).ConfigureAwait(true);
        using HttpResponseMessage second = await scenario.Administrator.Session.GetAsync($"{scenario.InvitationsPath}?page=2").ConfigureAwait(true);
        using JsonDocument firstBody = JsonDocument.Parse(await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using JsonDocument secondBody = JsonDocument.Parse(await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(21, firstBody.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(20, firstBody.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal("person20@example.test", firstBody.RootElement.GetProperty("items")[0].GetProperty("email").GetString());
        Assert.Equal(1, secondBody.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal("person00@example.test", secondBody.RootElement.GetProperty("items")[0].GetProperty("email").GetString());
    }

    [Fact]
    public async Task AMemberGets403AndOutsidersGet404()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount member = await scenario.SignInAsync("member@example.test").ConfigureAwait(true);
        using SeededAccount outsider = await scenario.SignInAsync("outsider@example.test", member: false).ConfigureAwait(true);
        using SeededAccount blocked = await scenario.SignInAsync("blocked@example.test", MembershipRole.Administrator, MembershipStatus.Blocked).ConfigureAwait(true);
        _ = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "secret@example.test").ConfigureAwait(true);

        using HttpResponseMessage asMember = await member.Session.GetAsync(scenario.InvitationsPath).ConfigureAwait(true);
        using HttpResponseMessage asOutsider = await outsider.Session.GetAsync(scenario.InvitationsPath).ConfigureAwait(true);
        using HttpResponseMessage asBlocked = await blocked.Session.GetAsync(scenario.InvitationsPath).ConfigureAwait(true);

        using JsonDocument forbidden = await ProblemAssert.HoldsAsync(asMember, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument notFound = await ProblemAssert.HoldsAsync(asOutsider, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument blockedProblem = await ProblemAssert.HoldsAsync(asBlocked, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.DoesNotContain("secret@example.test", await ProblemAssert.BodyWithoutTraceAsync(asMember).ConfigureAwait(true), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutASessionItAnswers401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync($"/api/organizations/{Guid.CreateVersion7()}/invitations").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AHugePageNumberAnswersAnEmptyPageInsteadOfFailing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        _ = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "person@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.GetAsync($"{scenario.InvitationsPath}?page=2147483647").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(1, body.RootElement.GetProperty("total").GetInt32());
    }
}