namespace Aspiready.Core.Infrastructure.Identity;

public static class PendingAuthenticatorKeyScope
{
    private static readonly AsyncLocal<PendingKey?> Current = new();

    public static IDisposable Begin(Guid accountId, string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        PendingKey? previous = Current.Value;
        Current.Value = new PendingKey(accountId, key);

        return new Lease(previous);
    }

    public static string? KeyFor(Guid accountId)
    {
        PendingKey? current = Current.Value;

        return current is not null && current.AccountId == accountId ? current.Key : null;
    }

    private sealed record PendingKey(Guid AccountId, string Key);

    private sealed class Lease(PendingKey? previous) : IDisposable
    {
        public void Dispose()
        {
            Current.Value = previous;
        }
    }
}