namespace Aspiready.Worker.Maintenance;

internal static class MaintenanceHostingExtensions
{
    public static TBuilder AddAuthenticationStatePurge<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddOptions<MaintenanceOptions>()
            .Bind(builder.Configuration.GetSection(MaintenanceOptions.SectionName))
            .Validate(options => options.PurgeInterval >= TimeSpan.FromSeconds(1), "Maintenance__PurgeInterval must be at least one second.")
            .ValidateOnStart();
        _ = builder.Services.AddHostedService<AuthenticationStatePurgeService>();

        return builder;
    }
}