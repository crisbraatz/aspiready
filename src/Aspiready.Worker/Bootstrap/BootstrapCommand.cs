using Aspiready.Core.Features.Platform.Bootstrap.RunBootstrap;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Worker.Hosting;

namespace Aspiready.Worker.Bootstrap;

internal static class BootstrapCommand
{
    public const string Name = "bootstrap";

    public static async Task<int> RunAsync(HostApplicationBuilder builder, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddWorkerServices(listenForMessages: false);

        IHost host = builder.Build();
        using (host)
        {
            await host.Services.GetRequiredService<PlatformDatabaseInitializer>().EnsureAsync(cancellationToken).ConfigureAwait(false);
            await host.StartAsync(cancellationToken).ConfigureAwait(false);

            BootstrapResult result = await host.Services.GetRequiredService<BootstrapRunner>().RunAsync(cancellationToken).ConfigureAwait(false);

            await host.StopAsync(cancellationToken).ConfigureAwait(false);

            return result.Succeeded ? 0 : 1;
        }
    }
}