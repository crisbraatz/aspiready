using Microsoft.Extensions.Logging;

namespace Aspiready.Tests.Infrastructure;

internal sealed class CapturingLoggerProvider(LogSink sink) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName)
    {
        return new CapturingLogger(sink);
    }

    public void Dispose()
    {
    }

    private sealed class CapturingLogger(LogSink sink) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);

            sink.Add(formatter(state, exception));

            if (exception is not null)
            {
                sink.Add(exception.ToString());
            }
        }
    }
}