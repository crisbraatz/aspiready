using Aspiready.Core.Common.Email;
using Aspiready.Worker.Hosting;


using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using Wolverine;

namespace Aspiready.Tests.Infrastructure;

internal static class WorkerHostFactory
{
    public static HostApplicationBuilder CreateBuilder(IntegrationFixture fixture, IEnumerable<KeyValuePair<string, string?>>? extraSettings = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });

        _ = builder.Configuration.AddInMemoryCollection(fixture.Settings);
        _ = builder.Configuration.AddInMemoryCollection(extraSettings ?? []);

        _ = builder.Logging.ClearProviders();
        _ = builder.Services.AddSingleton<ILoggerProvider>(_ => new CapturingLoggerProvider(fixture.Logs));
        _ = builder.Logging.SetMinimumLevel(LogLevel.Information);

        _ = builder.Services.Replace(ServiceDescriptor.Singleton<TimeProvider>(fixture.Time));
        _ = builder.Services.Replace(ServiceDescriptor.Singleton<IEmailSender>(fixture.Emails));

        return builder;
    }

    public static async Task<IHost> StartAsync(
        IntegrationFixture fixture,
        CancellationToken cancellationToken,
        IEnumerable<KeyValuePair<string, string?>>? extraSettings = null)
    {
        await PlatformDatabase.EnsureAsync(fixture.ServerConnectionString, fixture.PlatformConnectionString, cancellationToken).ConfigureAwait(false);

        HostApplicationBuilder builder = CreateBuilder(fixture, extraSettings);

        _ = builder.AddWorkerServices(listenForMessages: true);
        _ = builder.Services.Replace(ServiceDescriptor.Singleton<TimeProvider>(fixture.Time));
        _ = builder.Services.Replace(ServiceDescriptor.Singleton<IEmailSender>(fixture.Emails));
        _ = builder.Services.RunWolverineInSoloMode();

        IHost host = builder.Build();

        await host.StartAsync(cancellationToken).ConfigureAwait(false);

        return host;
    }
}