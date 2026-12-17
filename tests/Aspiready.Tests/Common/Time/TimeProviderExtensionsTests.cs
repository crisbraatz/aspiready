using Aspiready.Core.Common.Time;

using Microsoft.Extensions.Time.Testing;

namespace Aspiready.Tests.Common.Time;

[Trait("Category", "Unit")]
public sealed class TimeProviderExtensionsTests
{
    [Fact]
    public void TheStorableTimeKeepsWholeMicrosecondsOnly()
    {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 7, 13, 19, 27, TimeSpan.Zero).AddTicks(5064478));

        DateTimeOffset now = clock.GetStorableUtcNow();

        Assert.Equal(0, now.Ticks % TimeSpan.TicksPerMicrosecond);
        Assert.Equal(clock.GetUtcNow().AddTicks(-8), now);
    }

    [Fact]
    public void ATimeWithoutExtraPrecisionIsUnchanged()
    {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 7, 13, 19, 27, TimeSpan.Zero));

        Assert.Equal(clock.GetUtcNow(), clock.GetStorableUtcNow());
    }
}