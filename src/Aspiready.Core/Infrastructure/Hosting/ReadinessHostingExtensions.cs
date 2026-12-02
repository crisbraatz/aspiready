using Aspiready.Core.Infrastructure.Health;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Infrastructure.Hosting;

public static class ReadinessHostingExtensions
{
    public const string ReadyTag = "ready";

    public static TBuilder AddPostgresAndRabbitMqReadiness<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddHealthChecks()
            .AddCheck<PostgresReadinessCheck>("postgres", tags: [ReadyTag])
            .AddCheck<RabbitMqReadinessCheck>("rabbitmq", tags: [ReadyTag]);

        return builder;
    }
}