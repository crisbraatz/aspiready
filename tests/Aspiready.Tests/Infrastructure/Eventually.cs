namespace Aspiready.Tests.Infrastructure;

internal static class Eventually
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    public static async Task HoldsAsync(Func<Task<bool>> condition, string because)
    {
        ArgumentNullException.ThrowIfNull(condition);

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        DateTimeOffset deadline = DateTimeOffset.UtcNow + DefaultTimeout;

        while (DateTimeOffset.UtcNow < deadline)
        {
            if (await condition().ConfigureAwait(false))
            {
                return;
            }

            await Task.Delay(PollInterval, cancellationToken).ConfigureAwait(false);
        }

        Assert.Fail($"Timed out waiting for: {because}");
    }

    public static async Task HoldsAsync(Func<bool> condition, string because)
    {
        ArgumentNullException.ThrowIfNull(condition);

        await HoldsAsync(() => Task.FromResult(condition()), because).ConfigureAwait(false);
    }
}