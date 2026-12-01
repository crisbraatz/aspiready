using Aspiready.Core.Infrastructure.Health;
using Aspiready.Core.Infrastructure.Hosting;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

if (args is ["health"])
{
    HealthProbeOptions probeOptions = builder.Configuration.GetSection(HealthProbeOptions.SectionName).Get<HealthProbeOptions>() ?? new HealthProbeOptions();
    bool isHealthy = await FileHealthProbe.IsHealthyAsync(probeOptions, TimeProvider.System, CancellationToken.None).ConfigureAwait(false);

    return isHealthy ? 0 : 1;
}

builder.AddHostDefaults();
builder.AddFileHealthCheckPublisher();

IHost host = builder.Build();

await host.RunAsync().ConfigureAwait(false);

return 0;