extern alias ApiAssembly;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

using Wolverine;

namespace Aspiready.Tests.Infrastructure;

internal sealed class ApiFactory(IntegrationFixture fixture, IReadOnlyDictionary<string, string?>? overrides = null, Action<IServiceCollection>? configureServices = null) : WebApplicationFactory<ApiAssembly::Program>
{
    public static readonly Uri PublicAddress = new("https://localhost");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        foreach (KeyValuePair<string, string?> setting in fixture.Settings)
        {
            _ = builder.UseSetting(setting.Key, setting.Value);
        }

        foreach (KeyValuePair<string, string?> setting in overrides ?? new Dictionary<string, string?>(StringComparer.Ordinal))
        {
            _ = builder.UseSetting(setting.Key, setting.Value);
        }

        _ = builder.ConfigureLogging(logging =>
        {
            _ = logging.ClearProviders();
            _ = logging.AddProvider(new CapturingLoggerProvider(fixture.Logs));
            _ = logging.SetMinimumLevel(LogLevel.Information);
        });

        _ = builder.ConfigureServices(services =>
        {
            _ = services.Replace(ServiceDescriptor.Singleton<TimeProvider>(fixture.Time));
            _ = services.RunWolverineInSoloMode();
            configureServices?.Invoke(services);
        });
    }
}