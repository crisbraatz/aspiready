using System.Collections.Concurrent;

using Aspiready.Core.Common.Email;

namespace Aspiready.Tests.Infrastructure;

internal sealed class RecordingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailContent> _delivered = new();

    private int _attempts;

    public IReadOnlyList<EmailContent> Delivered => [.. _delivered];

    public int Attempts => Volatile.Read(ref _attempts);

    public Func<int, Exception?>? FailureForAttempt { get; set; }

    public Func<int, CancellationToken, Task>? OnBeforeSendAsync { get; set; }

    public async Task SendAsync(EmailContent content, CancellationToken cancellationToken)
    {
        int attempt = Interlocked.Increment(ref _attempts);
        Func<int, CancellationToken, Task>? beforeSend = OnBeforeSendAsync;

        if (beforeSend is not null)
        {
            await beforeSend(attempt, cancellationToken).ConfigureAwait(false);
        }

        Exception? failure = FailureForAttempt?.Invoke(attempt);

        if (failure is not null)
        {
            throw failure;
        }

        _delivered.Enqueue(content);
    }

    public void Clear()
    {
        _delivered.Clear();
        _ = Interlocked.Exchange(ref _attempts, 0);
        FailureForAttempt = null;
        OnBeforeSendAsync = null;
    }
}