namespace Aspiready.Core.Common.Time;

public static class StorableTime
{
    public static DateTimeOffset Truncate(DateTimeOffset value)
    {
        return value.AddTicks(-(value.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}