using System.Security.Cryptography;

using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Tests.Infrastructure.Storage;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

using JasperFx.Resources;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;

namespace Aspiready.Tests.Infrastructure;

internal sealed class IntegrationFixture : IAsyncDisposable
{
    public static readonly DateTimeOffset StartInstant = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    public const string StorageBucket = "aspiready-tests";

    private const ushort StoragePort = 9000;

    private static readonly string[] ListenerQueues =
    [
        MessagingHostingExtensions.InvitationEmailQueue,
        MessagingHostingExtensions.SecurityNotificationEmailQueue,
        MessagingHostingExtensions.MembershipNotificationEmailQueue,
        MessagingHostingExtensions.NoteNotificationEmailQueue,
        MessagingHostingExtensions.AccountAdministrationNotificationEmailQueue,
        MessagingHostingExtensions.OrganizationStatusNotificationEmailQueue,
        MessagingHostingExtensions.RecoveryCodeEmailQueue,
        MessagingHostingExtensions.EmailChangeEmailQueue,
        MessagingHostingExtensions.AccountDeletionEmailQueue,
        MessagingHostingExtensions.OrganizationProvisioningQueue,
        MessagingHostingExtensions.ObjectStorageCleanupQueue,
    ];

    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(15);

    private static readonly TimeSpan DrainPollInterval = TimeSpan.FromMilliseconds(100);

    private static readonly SemaphoreSlim SharedGate = new(1, 1);

    private static IntegrationFixture? s_shared;

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("docker.io/library/postgres:19.0")
        .WithDatabase("platform")
        .WithCommand("-c", "max_connections=1000")
        .Build();

    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("docker.io/library/rabbitmq:4.4.1-management").Build();

    private readonly RedisContainer _valkey = new RedisBuilder("docker.io/valkey/valkey:9.2.1").Build();

    private readonly IContainer _rustFs = new ContainerBuilder("docker.io/rustfs/rustfs:1.0.7")
        .WithPortBinding(StoragePort, assignRandomHostPort: true)
        .WithEnvironment("RUSTFS_ACCESS_KEY", StorageAccessKey)
        .WithEnvironment("RUSTFS_SECRET_KEY", StorageSecretKey)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(StoragePort).ForPath("/health")))
        .Build();

    private readonly SemaphoreSlim _hostGate = new(1, 1);

    private IHost? _worker;

    private ApiFactory? _api;

    public FakeTimeProvider Time { get; } = new(StartInstant);

    public RecordingEmailSender Emails { get; } = new();

    public LogSink Logs { get; } = new();

    public string PlatformConnectionString => _postgres.GetConnectionString();

    public string ServerConnectionString
    {
        get
        {
            NpgsqlConnectionStringBuilder builder = new(_postgres.GetConnectionString())
            {
                Database = "postgres",
            };

            return builder.ConnectionString;
        }
    }

    public string RabbitMqConnectionString => _rabbitMq.GetConnectionString();

    public string ValkeyConnectionString => _valkey.GetConnectionString();

    public string StorageServiceUrl => $"http://{_rustFs.Hostname}:{_rustFs.GetMappedPublicPort(StoragePort)}";

    public static string StorageAccessKey { get; } = "access" + Guid.NewGuid().ToString("N");

    public static string StorageSecretKey { get; } = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");

    public static string DataProtectionKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public IReadOnlyDictionary<string, string?> Settings => new Dictionary<string, string?>(StringComparer.Ordinal)
    {
        ["ConnectionStrings:platform"] = PlatformConnectionString,
        ["ConnectionStrings:postgres"] = ServerConnectionString,
        ["ConnectionStrings:rabbitmq"] = RabbitMqConnectionString,
        ["ConnectionStrings:valkey"] = ValkeyConnectionString,
        ["Storage:ServiceUrl"] = StorageServiceUrl,
        ["Storage:AccessKey"] = StorageAccessKey,
        ["Storage:SecretKey"] = StorageSecretKey,
        ["Storage:Bucket"] = StorageBucket,
        ["DataProtection:KeyEncryptionKey"] = DataProtectionKey,
        ["Smtp:Host"] = "localhost",
        ["Smtp:Port"] = "1025",
        ["Smtp:SecureSocketOptions"] = "None",
        ["Smtp:FromAddress"] = "no-reply@aspiready.test",
        ["Site:PublicUrl"] = "https://localhost",
        ["Passkeys:ServerDomain"] = "localhost",
        ["RateLimiting:General:AnonymousPerClientAddress"] = "1000000",
        ["RateLimiting:General:ClientAddressCeiling"] = "1000000",
        ["RateLimiting:General:Account"] = "1000000",
        ["RateLimiting:General:Organization"] = "1000000",
        ["Maintenance:PurgeInterval"] = "365.00:00:00",
    };

    public static async Task<IntegrationFixture> GetSharedAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        await SharedGate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (s_shared is null)
            {
                IntegrationFixture fixture = new();

                try
                {
                    await fixture.StartAsync(cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                    await fixture.DisposeAsync().ConfigureAwait(false);
                    throw;
                }

                s_shared = fixture;
                AppDomain.CurrentDomain.ProcessExit += (_, _) => fixture.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }

            return s_shared;
        }
        finally
        {
            _ = SharedGate.Release();
        }
    }

    public static async Task ResetSharedAsync()
    {
        IntegrationFixture fixture = await GetSharedAsync().ConfigureAwait(false);

        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public async Task<string> ListRabbitMqQueuesAsync()
    {
        ExecResult result = await _rabbitMq.ExecAsync(["rabbitmqctl", "list_queues", "name", "type", "--quiet"], TestContext.Current.CancellationToken).ConfigureAwait(false);
        Assert.Equal(0, result.ExitCode);

        return result.Stdout;
    }

    public async Task<int> CountRabbitMqMessagesAsync(string queue)
    {
        ExecResult result = await _rabbitMq.ExecAsync(["rabbitmqctl", "list_queues", "name", "messages", "--quiet"], TestContext.Current.CancellationToken).ConfigureAwait(false);
        Assert.Equal(0, result.ExitCode);

        string? line = result.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(row => row.StartsWith(queue + "\t", StringComparison.Ordinal));

        return line is null ? 0 : int.Parse(line.Split('\t')[1], System.Globalization.CultureInfo.InvariantCulture);
    }

    public async Task<int> CountListenerMessagesAsync()
    {
        IReadOnlyDictionary<string, int> queues = await ListRabbitMqQueueMessagesAsync().ConfigureAwait(false);

        return ListenerQueues.Sum(queue => queues.GetValueOrDefault(queue));
    }

    public async Task<int> CountAllRabbitMqMessagesAsync()
    {
        IReadOnlyDictionary<string, int> queues = await ListRabbitMqQueueMessagesAsync().ConfigureAwait(false);

        return queues.Values.Sum();
    }

    public async Task<int> TakeRabbitMqMessagesAsync(string queue)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        ConnectionFactory factory = new() { Uri = new Uri(RabbitMqConnectionString) };
        IConnection connection = await factory.CreateConnectionAsync(cancellationToken).ConfigureAwait(false);

        await using (connection.ConfigureAwait(false))
        {
            IChannel channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken).ConfigureAwait(false);

            await using (channel.ConfigureAwait(false))
            {
                int taken = 0;

                try
                {
                    while (await channel.BasicGetAsync(queue, autoAck: true, cancellationToken).ConfigureAwait(false) is not null)
                    {
                        taken++;
                    }
                }
                catch (OperationInterruptedException)
                {
                    return taken;
                }

                return taken;
            }
        }
    }

    public async Task<IHost> GetWorkerAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        await _hostGate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            _worker ??= await WorkerHostFactory.StartAsync(this, cancellationToken).ConfigureAwait(false);

            return _worker;
        }
        finally
        {
            _ = _hostGate.Release();
        }
    }

    public async Task DiscardWorkerAsync()
    {
        await _hostGate.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

        try
        {
            if (_worker is not null)
            {
                await _worker.StopAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
                _worker.Dispose();
                _worker = null;
            }
        }
        finally
        {
            _ = _hostGate.Release();
        }
    }

    public ApiFactory CreateApi(IReadOnlyDictionary<string, string?>? overrides = null, Action<IServiceCollection>? configureServices = null)
    {
        ApiFactory factory = new(this, overrides, configureServices);
        _ = factory.Server;

        return factory;
    }

    public async Task<ApiFactory> GetApiAsync()
    {
        await _hostGate.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

        try
        {
            _api ??= CreateApi();

            return _api;
        }
        finally
        {
            _ = _hostGate.Release();
        }
    }

    public async Task ResetAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        await PlatformDatabase.EnsureAsync(ServerConnectionString, PlatformConnectionString, cancellationToken).ConfigureAwait(false);

        await DrainMessagingAsync(cancellationToken).ConfigureAwait(false);

        Emails.Clear();
        Logs.Clear();

        if (_worker is not null)
        {
            await _worker.ResetResourceState(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await PurgeNonEmptyRabbitMqQueuesAsync().ConfigureAwait(false);
        }

        await AwaitEmptyQueuesAsync(cancellationToken).ConfigureAwait(false);
        await DatabaseReset.ResetAsync(PlatformConnectionString, cancellationToken).ConfigureAwait(false);
        await DatabaseReset.ResetOrganizationsAsync(ServerConnectionString, cancellationToken).ConfigureAwait(false);

        ExecResult flush = await _valkey.ExecAsync(["valkey-cli", "FLUSHALL"], cancellationToken).ConfigureAwait(false);
        Assert.Equal(0, flush.ExitCode);
    }

    public async ValueTask DisposeAsync()
    {
        if (_api is not null)
        {
            await _api.DisposeAsync().ConfigureAwait(false);
        }

        if (_worker is not null)
        {
            await _worker.StopAsync().ConfigureAwait(false);
            _worker.Dispose();
        }

        await _postgres.DisposeAsync().ConfigureAwait(false);
        await _rabbitMq.DisposeAsync().ConfigureAwait(false);
        await _valkey.DisposeAsync().ConfigureAwait(false);
        await _rustFs.DisposeAsync().ConfigureAwait(false);

        _hostGate.Dispose();
    }

    private async Task DrainMessagingAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow + DrainTimeout;

        while (DateTimeOffset.UtcNow < deadline)
        {
            long inFlight = await PlatformData.InFlightMessagesAsync(this, cancellationToken).ConfigureAwait(false);
            int queued = _worker is null ? 0 : await CountListenerMessagesAsync().ConfigureAwait(false);

            if (inFlight == 0 && queued == 0)
            {
                return;
            }

            await Task.Delay(DrainPollInterval, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task AwaitEmptyQueuesAsync(CancellationToken cancellationToken)
    {
        if (_worker is null)
        {
            return;
        }

        DateTimeOffset deadline = DateTimeOffset.UtcNow + DrainTimeout;

        while (DateTimeOffset.UtcNow < deadline && await CountAllRabbitMqMessagesAsync().ConfigureAwait(false) > 0)
        {
            await Task.Delay(DrainPollInterval, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task PurgeNonEmptyRabbitMqQueuesAsync()
    {
        IReadOnlyDictionary<string, int> queues = await ListRabbitMqQueueMessagesAsync().ConfigureAwait(false);

        foreach ((string queue, int messages) in queues)
        {
            if (messages > 0)
            {
                _ = await TakeRabbitMqMessagesAsync(queue).ConfigureAwait(false);
            }
        }
    }

    private async Task<IReadOnlyDictionary<string, int>> ListRabbitMqQueueMessagesAsync()
    {
        ExecResult result = await _rabbitMq.ExecAsync(["rabbitmqctl", "list_queues", "name", "messages", "--quiet"], TestContext.Current.CancellationToken).ConfigureAwait(false);
        Assert.Equal(0, result.ExitCode);

        Dictionary<string, int> queues = new(StringComparer.Ordinal);

        foreach (string[] columns in result.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(row => row.Split('\t')))
        {
            if (columns.Length == 2 && int.TryParse(columns[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int messages))
            {
                queues[columns[0]] = messages;
            }
        }

        return queues;
    }

    private async Task StartAsync(CancellationToken cancellationToken)
    {
        await Task.WhenAll(
            _postgres.StartAsync(cancellationToken),
            _rabbitMq.StartAsync(cancellationToken),
            _valkey.StartAsync(cancellationToken),
            _rustFs.StartAsync(cancellationToken)).ConfigureAwait(false);

        await StorageTestSupport.CreateBucketAsync(this, cancellationToken).ConfigureAwait(false);
    }
}