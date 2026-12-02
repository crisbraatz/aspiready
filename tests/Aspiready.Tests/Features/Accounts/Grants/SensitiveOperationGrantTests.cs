using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Grants;

[Trait("Category", "Integration")]
public sealed class SensitiveOperationGrantTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task AGrantedOperationIsConsumedExactlyOnce()
    {
        (IntegrationFixture fixture, Guid accountId, Guid grantId) = await SeedAsync(GrantState.Granted).ConfigureAwait(true);
        GrantRequirement requirement = GrantRequirement.ForAccount(accountId, SensitiveOperations.TotpEnable);

        bool first = await ConsumeAsync(fixture, requirement, grantId).ConfigureAwait(true);
        bool second = await ConsumeAsync(fixture, requirement, grantId).ConfigureAwait(true);

        Assert.True(first);
        Assert.False(second);
        SensitiveOperationGrant grant = await LoadAsync(fixture, grantId).ConfigureAwait(true);
        Assert.Equal(GrantState.Consumed, grant.State);
        Assert.Equal(fixture.Time.GetUtcNow(), grant.ConsumedAt);
    }

    [Fact]
    public async Task ConcurrentConsumersSucceedExactlyOnce()
    {
        (IntegrationFixture fixture, Guid accountId, Guid grantId) = await SeedAsync(GrantState.Granted).ConfigureAwait(true);
        GrantRequirement requirement = GrantRequirement.ForAccount(accountId, SensitiveOperations.TotpEnable);

        bool[] results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ConsumeAsync(fixture, requirement, grantId))).ConfigureAwait(true);

        Assert.Equal(1, results.Count(result => result));
    }

    [Fact]
    public async Task AnotherAccountActionResourceOrOrganizationDoesNotMatch()
    {
        (IntegrationFixture fixture, Guid accountId, Guid grantId) = await SeedAsync(GrantState.Granted).ConfigureAwait(true);
        GrantRequirement[] mismatches =
        [
            GrantRequirement.ForAccount(Guid.NewGuid(), SensitiveOperations.TotpEnable),
            GrantRequirement.ForAccount(accountId, SensitiveOperations.TotpDisable),
            new GrantRequirement(accountId, SensitiveOperations.TotpEnable, "another-resource", OrganizationId: null),
            new GrantRequirement(accountId, SensitiveOperations.TotpEnable, ResourceId: null, OrganizationId: null),
            new GrantRequirement(accountId, SensitiveOperations.TotpEnable, accountId.ToString(), Guid.NewGuid()),
        ];

        foreach (GrantRequirement mismatch in mismatches)
        {
            Assert.False(await ConsumeAsync(fixture, mismatch, grantId).ConfigureAwait(true));
            Assert.False(await IsUsableAsync(fixture, mismatch, grantId).ConfigureAwait(true));
        }

        Assert.False(await ConsumeAsync(fixture, GrantRequirement.ForAccount(accountId, SensitiveOperations.TotpEnable), Guid.NewGuid()).ConfigureAwait(true));
        Assert.Equal(GrantState.Granted, (await LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AnOrganizationBoundGrantOnlyMatchesItsOrganization()
    {
        Guid organizationId = Guid.NewGuid();
        (IntegrationFixture fixture, Guid accountId, Guid grantId) = await SeedAsync(GrantState.Granted, organizationId, resourceId: "resource-1").ConfigureAwait(true);

        Assert.False(await ConsumeAsync(fixture, new GrantRequirement(accountId, SensitiveOperations.TotpEnable, "resource-1", Guid.NewGuid()), grantId).ConfigureAwait(true));
        Assert.False(await ConsumeAsync(fixture, new GrantRequirement(accountId, SensitiveOperations.TotpEnable, "resource-1", OrganizationId: null), grantId).ConfigureAwait(true));
        Assert.True(await ConsumeAsync(fixture, new GrantRequirement(accountId, SensitiveOperations.TotpEnable, "resource-1", organizationId), grantId).ConfigureAwait(true));
    }

    [Theory]
    [InlineData(GrantState.Pending)]
    [InlineData(GrantState.PasskeyVerified)]
    [InlineData(GrantState.Failed)]
    [InlineData(GrantState.Consumed)]
    public async Task OnlyAGrantedGrantCanBeConsumed(GrantState state)
    {
        (IntegrationFixture fixture, Guid accountId, Guid grantId) = await SeedAsync(state).ConfigureAwait(true);
        GrantRequirement requirement = GrantRequirement.ForAccount(accountId, SensitiveOperations.TotpEnable);

        Assert.False(await IsUsableAsync(fixture, requirement, grantId).ConfigureAwait(true));
        Assert.False(await ConsumeAsync(fixture, requirement, grantId).ConfigureAwait(true));
        Assert.Equal(state, (await LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AGrantExpiresAfterFiveMinutes()
    {
        (IntegrationFixture fixture, Guid accountId, Guid grantId) = await SeedAsync(GrantState.Granted).ConfigureAwait(true);
        GrantRequirement requirement = GrantRequirement.ForAccount(accountId, SensitiveOperations.TotpEnable);

        fixture.Time.Advance(SensitiveOperationGrant.Lifetime - TimeSpan.FromSeconds(1));
        bool justBefore = await IsUsableAsync(fixture, requirement, grantId).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromSeconds(1));

        Assert.True(justBefore);
        Assert.False(await IsUsableAsync(fixture, requirement, grantId).ConfigureAwait(true));
        Assert.False(await ConsumeAsync(fixture, requirement, grantId).ConfigureAwait(true));
    }

    [Fact]
    public async Task CheckingUsabilityDoesNotConsumeTheGrant()
    {
        (IntegrationFixture fixture, Guid accountId, Guid grantId) = await SeedAsync(GrantState.Granted).ConfigureAwait(true);
        GrantRequirement requirement = GrantRequirement.ForAccount(accountId, SensitiveOperations.TotpEnable);

        Assert.True(await IsUsableAsync(fixture, requirement, grantId).ConfigureAwait(true));
        Assert.True(await IsUsableAsync(fixture, requirement, grantId).ConfigureAwait(true));

        SensitiveOperationGrant grant = await LoadAsync(fixture, grantId).ConfigureAwait(true);
        Assert.Equal(GrantState.Granted, grant.State);
        Assert.Null(grant.ConsumedAt);
    }

    [Fact]
    public void TheAccountRequirementUsesTheAccountAsItsResource()
    {
        Guid accountId = Guid.NewGuid();

        GrantRequirement requirement = GrantRequirement.ForAccount(accountId, SensitiveOperations.TotpDisable);

        Assert.Equal(accountId, requirement.AccountId);
        Assert.Equal(accountId.ToString(), requirement.ResourceId, StringComparer.Ordinal);
        Assert.Null(requirement.OrganizationId);
    }

    private static async Task<(IntegrationFixture Fixture, Guid AccountId, Guid GrantId)> SeedAsync(GrantState state, Guid? organizationId = null, string? resourceId = null)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services).ConfigureAwait(false);
        Guid grantId = Guid.NewGuid();
        DateTimeOffset now = fixture.Time.GetUtcNow();
        PlatformDbContext platform = PlatformData.Open(fixture);

        await using (platform.ConfigureAwait(false))
        {
            _ = platform.SensitiveOperationGrants.Add(new SensitiveOperationGrant
            {
                Id = grantId,
                AccountId = accountId,
                Action = SensitiveOperations.TotpEnable,
                ResourceId = resourceId ?? accountId.ToString(),
                OrganizationId = organizationId,
                State = state,
                CreatedAt = now,
                ExpiresAt = now + SensitiveOperationGrant.Lifetime,
            });
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return (fixture, accountId, grantId);
    }

    private static async Task<bool> ConsumeAsync(IntegrationFixture fixture, GrantRequirement requirement, Guid grantId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);

        await using (platform.ConfigureAwait(false))
        {
            return await SensitiveOperationGrantConsumer.ConsumeAsync(platform, requirement, grantId, fixture.Time.GetUtcNow(), TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<bool> IsUsableAsync(IntegrationFixture fixture, GrantRequirement requirement, Guid grantId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);

        await using (platform.ConfigureAwait(false))
        {
            return await SensitiveOperationGrantConsumer.IsUsableAsync(platform, requirement, grantId, fixture.Time.GetUtcNow(), TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<SensitiveOperationGrant> LoadAsync(IntegrationFixture fixture, Guid grantId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);

        await using (platform.ConfigureAwait(false))
        {
            return await platform.SensitiveOperationGrants.AsNoTracking().SingleAsync(grant => grant.Id == grantId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}