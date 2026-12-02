using Aspiready.Core.Features.Accounts.Passkeys;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

namespace Aspiready.Tests.Features.Accounts.Passkeys;

[Trait("Category", "Integration")]
public sealed class PasskeyChallengesTests : IAsyncLifetime
{
    private const string Hash = "challenge-hash";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task AChallengeIsConsumedExactlyOnce()
    {
        IntegrationFixture fixture = await IssueAsync().ConfigureAwait(true);

        bool first = await ConsumeAsync(fixture, PasskeyChallengeKind.SignIn, Hash, grantId: null).ConfigureAwait(true);
        bool second = await ConsumeAsync(fixture, PasskeyChallengeKind.SignIn, Hash, grantId: null).ConfigureAwait(true);

        Assert.True(first);
        Assert.False(second);
    }

    [Fact]
    public async Task ConcurrentConsumersSucceedExactlyOnce()
    {
        IntegrationFixture fixture = await IssueAsync().ConfigureAwait(true);

        bool[] results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ConsumeAsync(fixture, PasskeyChallengeKind.SignIn, Hash, grantId: null))).ConfigureAwait(true);

        Assert.Equal(1, results.Count(result => result));
    }

    [Fact]
    public async Task AChallengeExpiresAfterFiveMinutes()
    {
        IntegrationFixture fixture = await IssueAsync().ConfigureAwait(true);

        fixture.Time.Advance(PasskeyChallenges.Lifetime);

        Assert.False(await ConsumeAsync(fixture, PasskeyChallengeKind.SignIn, Hash, grantId: null).ConfigureAwait(true));
    }

    [Fact]
    public async Task AChallengeStillWorksJustBeforeItExpires()
    {
        IntegrationFixture fixture = await IssueAsync().ConfigureAwait(true);

        fixture.Time.Advance(PasskeyChallenges.Lifetime - TimeSpan.FromSeconds(1));

        Assert.True(await ConsumeAsync(fixture, PasskeyChallengeKind.SignIn, Hash, grantId: null).ConfigureAwait(true));
    }

    [Fact]
    public async Task AChallengeIsBoundToItsKindAndItsGrant()
    {
        IntegrationFixture fixture = await IssueAsync().ConfigureAwait(true);

        Assert.False(await ConsumeAsync(fixture, PasskeyChallengeKind.Grant, Hash, grantId: null).ConfigureAwait(true));
        Assert.False(await ConsumeAsync(fixture, PasskeyChallengeKind.SignIn, Hash, Guid.NewGuid()).ConfigureAwait(true));
        Assert.False(await ConsumeAsync(fixture, PasskeyChallengeKind.SignIn, "another-hash", grantId: null).ConfigureAwait(true));
        Assert.True(await ConsumeAsync(fixture, PasskeyChallengeKind.SignIn, Hash, grantId: null).ConfigureAwait(true));
    }

    private static async Task<IntegrationFixture> IssueAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        PlatformDbContext platform = PlatformData.Open(fixture);

        await using (platform.ConfigureAwait(false))
        {
            PasskeyChallenges.Issue(platform, PasskeyChallengeKind.SignIn, Hash, grantId: null, fixture.Time.GetUtcNow());
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return fixture;
    }

    private static async Task<bool> ConsumeAsync(IntegrationFixture fixture, PasskeyChallengeKind kind, string hash, Guid? grantId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);

        await using (platform.ConfigureAwait(false))
        {
            return await PasskeyChallenges.ConsumeAsync(platform, kind, hash, grantId, fixture.Time.GetUtcNow(), TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}