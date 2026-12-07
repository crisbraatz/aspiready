namespace Aspiready.Core.Common.Time;

public static class TimeProviderExtensions
{
    public static DateTimeOffset GetStorableUtcNow(this TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        return StorableTime.Truncate(timeProvider.GetUtcNow());
    }
}