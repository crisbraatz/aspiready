using Aspiready.Tests.Infrastructure;

namespace Aspiready.Tests.Support;

internal static class LockWaiters
{
    private const string WaitingForLockSql = "SELECT count(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock'";

    public static async Task WaitForOneAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(15);

        while (await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, WaitingForLockSql, cancellationToken).ConfigureAwait(false) == 0)
        {
            Assert.True(DateTimeOffset.UtcNow < deadline, "The request never waited for a database lock.");

            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken).ConfigureAwait(false);
        }
    }
}