using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Aspiready.Core.Infrastructure.Health;

public static class FileHealthHostingExtensions
{
    public static TBuilder AddFileHealthCheckPublisher<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.Configure<HealthProbeOptions>(builder.Configuration.GetSection(HealthProbeOptions.SectionName));
        builder.Services.TryAddSingleton(TimeProvider.System);
        _ = builder.Services.AddSingleton<IHealthCheckPublisher>(services => new FileHealthCheckPublisher(
            services.GetRequiredService<IOptions<HealthProbeOptions>>(),
            services.GetRequiredService<TimeProvider>()));
        _ = builder.Services.AddOptions<HealthCheckPublisherOptions>()
            .Configure<IOptions<HealthProbeOptions>>((publisher, probe) =>
            {
                publisher.Delay = TimeSpan.FromSeconds(1);
                publisher.Period = probe.Value.PublishPeriod;
            });

        return builder;
    }
}