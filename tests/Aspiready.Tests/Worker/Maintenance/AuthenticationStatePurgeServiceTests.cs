using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Worker.Maintenance;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Worker.Maintenance;

[Trait("Category", "Integration")]
public sealed class AuthenticationStatePurgeServiceTests : IAsyncLifetime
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
    public void TheDefaultIntervalIsFifteenMinutes()
    {
        Assert.Equal(TimeSpan.FromMinutes(15), new MaintenanceOptions().PurgeInterval);
    }

    [Fact]
    public async Task TheServicePurgesExpiredStateWhenTheIntervalElapses()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Guid sessionId = Guid.CreateVersion7();
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account account = new()
            {
                Id = Guid.CreateVersion7(),
                UserName = "service@example.test",
                NormalizedUserName = "SERVICE@EXAMPLE.TEST",
                Email = "service@example.test",
                NormalizedEmail = "SERVICE@EXAMPLE.TEST",
                Name = "Service Person",
                Language = "en",
                Status = AccountStatus.Active,
                CreatedAt = now,
            };

            _ = platform.Users.Add(account);
            _ = platform.DeviceSessions.Add(new DeviceSession
            {
                Id = sessionId,
                AccountId = account.Id,
                TokenHash = SessionToken.Hash(SessionToken.Generate()),
                Browser = "Chrome",
                OperatingSystem = "Linux",
                CreatedAt = now - TimeSpan.FromDays(2),
                LastUsedAt = now - TimeSpan.FromDays(2),
            });
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        fixture.Time.Advance(TimeSpan.FromMinutes(16));

        await Eventually.HoldsAsync(async () =>
        {
            PlatformDbContext check = PlatformData.Open(fixture);
            await using (check.ConfigureAwait(false))
            {
                return !await check.DeviceSessions.AnyAsync(session => session.Id == sessionId, TestContext.Current.CancellationToken).ConfigureAwait(false);
            }
        }, "the purge service removes the expired session").ConfigureAwait(true);
    }
}