using Aspiready.Core.Features.Platform.Bootstrap.RunBootstrap;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Infrastructure.Tenancy;

[Trait("Category", "Unit")]
public sealed class AdvisoryLockTests
{
    private const long FirstScope = 0x4153_5049_0003_0000;

    private const long SecondScope = 0x4153_5049_0004_0000;

    [Fact]
    public void KeyForWithScopeIsDeterministicAndSeparatesScopesAndIdentifiers()
    {
        Guid firstId = Guid.Parse("019b2d30-0000-7000-8000-000000000001");
        Guid secondId = Guid.Parse("019b2d30-0000-7000-8000-000000000002");

        long firstScoped = AdvisoryLock.KeyFor(FirstScope, firstId);
        long repeatedScoped = AdvisoryLock.KeyFor(FirstScope, firstId);
        long differentIdScoped = AdvisoryLock.KeyFor(FirstScope, secondId);
        long differentScope = AdvisoryLock.KeyFor(SecondScope, firstId);
        long unscoped = AdvisoryLock.KeyFor(firstId);

        Assert.Equal(firstScoped, repeatedScoped);
        Assert.NotEqual(firstScoped, differentIdScoped);
        Assert.NotEqual(firstScoped, differentScope);
        Assert.NotEqual(firstScoped, unscoped);
        Assert.NotEqual(BootstrapRunner.LockKey, firstScoped);
    }

    [Fact]
    public async Task AcquireForTransactionWithoutActiveTransactionThrowsInvalidOperationException()
    {
        DbContextOptions<PlatformDbContext> options = new DbContextOptionsBuilder<PlatformDbContext>()
            .UseNpgsql("Host=localhost;Database=platform;Username=postgres;Password=postgres")
            .Options;

        PlatformDbContext platform = new(options);
        await using (platform.ConfigureAwait(true))
        {
            _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                AdvisoryLock.AcquireForTransactionAsync(platform, FirstScope, TestContext.Current.CancellationToken)).ConfigureAwait(true);
        }
    }
}