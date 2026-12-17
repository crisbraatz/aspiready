using System.Diagnostics.CodeAnalysis;
using System.Reflection;

using StackExchange.Redis;

namespace Aspiready.Tests.Infrastructure;

internal sealed class FailingValkey
{
    private int _commandCount;

    public FailingValkey()
    {
        IDatabase database = DispatchProxy.Create<IDatabase, FailingDatabase>();
        ((FailingDatabase)(object)database).OnCommand = CountCommand;

        IConnectionMultiplexer multiplexer = DispatchProxy.Create<IConnectionMultiplexer, ConnectedMultiplexer>();
        ((ConnectedMultiplexer)(object)multiplexer).Database = database;

        Multiplexer = multiplexer;
    }

    public IConnectionMultiplexer Multiplexer { get; }

    public int CommandCount => Volatile.Read(ref _commandCount);

    private void CountCommand()
    {
        _ = Interlocked.Increment(ref _commandCount);
    }

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "DispatchProxy creates the instances.")]
    [SuppressMessage("Performance", "CA1852:Seal internal types", Justification = "DispatchProxy derives from the proxy type.")]
    internal class ConnectedMultiplexer : DispatchProxy
    {
        public IDatabase Database { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            return targetMethod?.Name switch
            {
                "get_IsConnected" => true,
                "GetDatabase" => Database,
                _ => throw new NotSupportedException(targetMethod?.Name),
            };
        }
    }

    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "DispatchProxy creates the instances.")]
    [SuppressMessage("Performance", "CA1852:Seal internal types", Justification = "DispatchProxy derives from the proxy type.")]
    internal class FailingDatabase : DispatchProxy
    {
        public Action OnCommand { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (!string.Equals(targetMethod?.Name, "ScriptEvaluateAsync", StringComparison.Ordinal))
            {
                throw new NotSupportedException(targetMethod?.Name);
            }

            OnCommand();

            return Task.FromException<RedisResult>(new TimeoutException("Valkey did not answer."));
        }
    }
}