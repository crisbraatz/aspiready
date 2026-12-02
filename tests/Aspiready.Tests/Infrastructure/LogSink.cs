using System.Collections.Concurrent;

namespace Aspiready.Tests.Infrastructure;

internal sealed class LogSink
{
    private readonly ConcurrentQueue<string> _messages = new();

    public IReadOnlyList<string> Messages => [.. _messages];

    public void Add(string message)
    {
        _messages.Enqueue(message);
    }

    public void Clear()
    {
        _messages.Clear();
    }
}