using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

namespace Aspiready.Tests.Features.Platform;

[Trait("Category", "Integration")]
public sealed class PlatformAccessTests : IAsyncLifetime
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
    public async Task AnActivePlatformAdministratorIsRecognized()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAsync(fixture, AccountStatus.Active, administrator: true).ConfigureAwait(true);

        Assert.True(await IsActiveAdministratorAsync(fixture, accountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task ABlockedPlatformAdministratorIsRefusedEvenWithTheAdministratorRowInPlace()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAsync(fixture, AccountStatus.Blocked, administrator: true).ConfigureAwait(true);

        Assert.False(await IsActiveAdministratorAsync(fixture, accountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task ARevokedAdministratorWithoutTheRowIsRefused()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAsync(fixture, AccountStatus.Active, administrator: false).ConfigureAwait(true);

        Assert.False(await IsActiveAdministratorAsync(fixture, accountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnUnknownAccountIsRefused()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        Assert.False(await IsActiveAdministratorAsync(fixture, Guid.CreateVersion7()).ConfigureAwait(true));
    }

    [Theory]
    [InlineData(AccountStatus.Active, true, true)]
    [InlineData(AccountStatus.Blocked, true, false)]
    [InlineData(AccountStatus.Active, false, false)]
    public async Task TheLockedResolutionTakesTheLockAndChecksAgain(AccountStatus status, bool administrator, bool expected)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAsync(fixture, status, administrator).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(expected, await PlatformAccess.ResolveForLockedChangeAsync(platform, accountId, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    private static async Task<bool> IsActiveAdministratorAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await PlatformAccess.IsActiveAdministratorAsync(platform, accountId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<Guid> SeedAsync(IntegrationFixture fixture, AccountStatus status, bool administrator)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            Account account = new()
            {
                Id = Guid.CreateVersion7(),
                UserName = $"{Guid.CreateVersion7():N}@example.test",
                Email = "person@example.test",
                Name = "Person",
                Language = "en",
                Status = status,
                CreatedAt = fixture.Time.GetUtcNow(),
            };

            _ = platform.Users.Add(account);

            if (administrator)
            {
                _ = platform.PlatformAdministrators.Add(new PlatformAdministrator { AccountId = account.Id, GrantedAt = fixture.Time.GetUtcNow() });
            }

            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            return account.Id;
        }
    }
}