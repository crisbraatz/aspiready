using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Accounts.Deletion.GetAccountDeletion;

[Trait("Category", "Integration")]
public sealed class GetAccountDeletionTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await AccountDeletionFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task AMemberWithoutAdministratorDutiesHasNoBlockers()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount member = await scenario.SignInAsync("plain-member@example.test").ConfigureAwait(true);

        using JsonDocument body = await GetAsync(member).ConfigureAwait(true);

        Assert.Empty(body.RootElement.GetProperty("blockers").EnumerateArray());
    }

    [Fact]
    public async Task TheSoleActivePlatformAdministratorIsBlocked()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "sole-platform@example.test").ConfigureAwait(true);

        using JsonDocument body = await GetAsync(administrator).ConfigureAwait(true);

        JsonElement blocker = Assert.Single(body.RootElement.GetProperty("blockers").EnumerateArray());
        Assert.Equal("platformAdministrator", blocker.GetProperty("kind").GetString());
        Assert.Equal(JsonValueKind.Null, blocker.GetProperty("organizationId").ValueKind);
    }

    [Fact]
    public async Task AnotherActivePlatformAdministratorLiftsTheBlockerButABlockedOneDoesNot()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "first-platform@example.test").ConfigureAwait(true);
        Guid other = await PlatformAccountSeed.AddAsync(fixture, api, "second-platform@example.test", "Sara Second", AccountStatus.Blocked, platformAdministrator: true).ConfigureAwait(true);

        using (JsonDocument blocked = await GetAsync(administrator).ConfigureAwait(true))
        {
            _ = Assert.Single(blocked.RootElement.GetProperty("blockers").EnumerateArray());
        }

        await PlatformAccountSeed.SetStatusAsync(fixture, other, AccountStatus.Active).ConfigureAwait(true);

        using JsonDocument lifted = await GetAsync(administrator).ConfigureAwait(true);

        Assert.Empty(lifted.RootElement.GetProperty("blockers").EnumerateArray());
    }

    [Theory]
    [InlineData(OrganizationStatus.Active, "active")]
    [InlineData(OrganizationStatus.Suspended, "suspended")]
    [InlineData(OrganizationStatus.NeedsConfiguration, "needsConfiguration")]
    public async Task TheSoleActiveAdministratorOfAnOrganizationInAnyStatusIsBlocked(OrganizationStatus status, string text)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: status).ConfigureAwait(true);

        using JsonDocument body = await GetAsync(scenario.Administrator).ConfigureAwait(true);

        JsonElement blocker = Assert.Single(body.RootElement.GetProperty("blockers").EnumerateArray());
        Assert.Equal("organizationAdministrator", blocker.GetProperty("kind").GetString());
        Assert.Equal(scenario.OrganizationId, blocker.GetProperty("organizationId").GetGuid());
        Assert.Equal("Acme", blocker.GetProperty("organizationName").GetString());
        Assert.Equal(text, blocker.GetProperty("organizationStatus").GetString());
    }

    [Fact]
    public async Task AnotherActiveAdministratorLiftsTheBlockerButBlockedOnesAndMembersDoNot()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        _ = await scenario.AddMemberAsync("blocked-membership@example.test", "Bia Blocked", MembershipRole.Administrator, MembershipStatus.Blocked).ConfigureAwait(true);
        _ = await scenario.AddMemberAsync("plain@example.test", "Pedro Plain").ConfigureAwait(true);
        Guid blockedAccount = await scenario.AddMemberAsync("blocked-account@example.test", "Caio Blocked", MembershipRole.Administrator).ConfigureAwait(true);
        await PlatformAccountSeed.SetStatusAsync(fixture, blockedAccount, AccountStatus.Blocked).ConfigureAwait(true);

        using (JsonDocument stillBlocked = await GetAsync(scenario.Administrator).ConfigureAwait(true))
        {
            _ = Assert.Single(stillBlocked.RootElement.GetProperty("blockers").EnumerateArray());
        }

        _ = await scenario.AddMemberAsync("second-admin@example.test", "Sara Second", MembershipRole.Administrator).ConfigureAwait(true);

        using JsonDocument lifted = await GetAsync(scenario.Administrator).ConfigureAwait(true);

        Assert.Empty(lifted.RootElement.GetProperty("blockers").EnumerateArray());
    }

    [Fact]
    public async Task EveryBlockerIsListedPlatformFirstThenOrganizationsByName()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount person = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "double-duty@example.test", organizationId: null, platformAdministrator: true).ConfigureAwait(true);
        SeededOrganization zulu = await OrganizationSeed.SeedAsync(fixture, "Zulu", "zulu-owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededOrganization alpha = await OrganizationSeed.SeedAsync(fixture, "Alpha", "alpha-owner@example.test", status: OrganizationStatus.Suspended).ConfigureAwait(true);
        await OrganizationMembershipSeed.AddAsync(fixture, person.AccountId, zulu.Organization.Id, MembershipRole.Administrator).ConfigureAwait(true);
        await OrganizationMembershipSeed.AddAsync(fixture, person.AccountId, alpha.Organization.Id, MembershipRole.Administrator).ConfigureAwait(true);

        using JsonDocument body = await GetAsync(person).ConfigureAwait(true);

        string[] listed = [.. body.RootElement.GetProperty("blockers").EnumerateArray().Select(blocker => blocker.GetProperty("organizationName").GetString() ?? "platform")];
        Assert.Equal(["platform", "Alpha", "Zulu"], listed);
    }

    [Fact]
    public async Task WithoutASessionTheAnswerIs401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync(AccountDeletionFlow.DeletionPath).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    private static async Task<JsonDocument> GetAsync(SeededAccount account)
    {
        using HttpResponseMessage response = await account.Session.GetAsync(AccountDeletionFlow.DeletionPath).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));
    }
}