using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Organizations.People;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Features.Organizations.People;

[Trait("Category", "Integration")]
public sealed class OrganizationPeopleTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task EachStateIsLabeledAndOnlyActiveMembersShowTheirNameAndId()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        Guid active = await scenario.AddMemberAsync("active@example.test", "Alice Active").ConfigureAwait(true);
        Guid removed = await scenario.AddMemberAsync("removed@example.test", "Rita Removed", status: MembershipStatus.Removed).ConfigureAwait(true);
        Guid blocked = await scenario.AddMemberAsync("blocked@example.test", "Bob Blocked", status: MembershipStatus.Blocked).ConfigureAwait(true);
        Guid deleted = await scenario.AddMemberAsync("deleted@example.test", "Dan Deleted").ConfigureAwait(true);
        using SeededAccount never = await scenario.SignInAsync("never@example.test", name: "Nia Never", member: false).ConfigureAwait(true);
        SeededOrganization other = await OrganizationSeed.SeedAsync(fixture, "Other", "owner2@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        Guid elsewhere = await OrganizationMembershipSeed.AddMemberAsync(fixture, scenario.Api, "elsewhere@example.test", "Eve Elsewhere", other.Organization.Id).ConfigureAwait(true);
        Guid unknown = Guid.NewGuid();

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = await platform.Users.Where(account => account.Id == deleted).ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Status, AccountStatus.Deleted), cancellationToken).ConfigureAwait(true);
        }

        IReadOnlyDictionary<Guid, OrganizationPerson> people = await scenario.Api.Services.GetRequiredService<OrganizationPeople>()
            .ResolveAsync(scenario.OrganizationId, [active, removed, blocked, deleted, never.AccountId, elsewhere, unknown, active], cancellationToken)
            .ConfigureAwait(true);

        Assert.Equal(7, people.Count);
        Assert.Equal(new OrganizationPerson(OrganizationPersonState.Active, active, "Alice Active", PhotoVersion: null), people[active]);
        Assert.Equal(OrganizationPerson.Deleted, people[deleted]);

        foreach (Guid former in new[] { removed, blocked, never.AccountId, elsewhere, unknown })
        {
            Assert.Equal(OrganizationPerson.Former, people[former]);
        }
    }

    [Fact]
    public async Task AnActiveMemberWhoseAccountIsBlockedKeepsTheirLabel()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        Guid account = await scenario.AddMemberAsync("active@example.test", "Alice Active").ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = await platform.Users.Where(candidate => candidate.Id == account).ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.Status, AccountStatus.Blocked), cancellationToken).ConfigureAwait(true);
        }

        IReadOnlyDictionary<Guid, OrganizationPerson> people = await scenario.Api.Services.GetRequiredService<OrganizationPeople>()
            .ResolveAsync(scenario.OrganizationId, [account], cancellationToken)
            .ConfigureAwait(true);

        Assert.Equal(OrganizationPersonState.Active, people[account].State);
        Assert.Equal("Alice Active", people[account].Name);
    }

    [Fact]
    public async Task NoIdsResolveToNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);

        IReadOnlyDictionary<Guid, OrganizationPerson> people = await scenario.Api.Services.GetRequiredService<OrganizationPeople>()
            .ResolveAsync(scenario.OrganizationId, [], TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.Empty(people);
    }
}