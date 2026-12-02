using Aspiready.Core.Infrastructure.Health;
using Aspiready.Core.Infrastructure.Hosting;
using Aspiready.Worker.Bootstrap;
using Aspiready.Worker.Hosting;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

if (args is ["health"])
{
    HealthProbeOptions probeOptions = builder.Configuration.GetSection(HealthProbeOptions.SectionName).Get<HealthProbeOptions>() ?? new HealthProbeOptions();
    bool isHealthy = await FileHealthProbe.IsHealthyAsync(probeOptions, TimeProvider.System, CancellationToken.None).ConfigureAwait(false);

    return isHealthy ? 0 : 1;
}

builder.AddHostDefaults();

if (args is [BootstrapCommand.Name])
{
    return await BootstrapCommand.RunAsync(builder, CancellationToken.None).ConfigureAwait(false);
}

builder.AddFileHealthCheckPublisher();
builder.AddWorkerServices(listenForMessages: true);

IHost host = builder.Build();

await host.RunAsync().ConfigureAwait(false);

return 0;