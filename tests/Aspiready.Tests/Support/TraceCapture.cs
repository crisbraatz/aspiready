using System.Diagnostics;

namespace Aspiready.Tests.Support;

internal sealed class TraceCapture : IDisposable
{
    private readonly ActivityListener _listener;

    private readonly List<string> _values = [];

    public TraceCapture()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (_values)
                {
                    _values.AddRange(activity.TagObjects.Select(tag => tag.Value?.ToString() ?? string.Empty));
                    _values.Add(activity.DisplayName);
                }
            },
        };

        ActivitySource.AddActivityListener(_listener);
    }

    public IReadOnlyList<string> Values
    {
        get
        {
            lock (_values)
            {
                return [.. _values];
            }
        }
    }

    public void Dispose()
    {
        _listener.Dispose();
    }
}