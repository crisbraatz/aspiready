using System.Reflection;

using Microsoft.AspNetCore.HttpOverrides;

using IPNetwork = System.Net.IPNetwork;

namespace Aspiready.Api.Infrastructure;

internal static class ForwardedHeadersExtensions
{
    private const string OpenApiGeneratorAssemblyName = "GetDocument.Insider";

    public static WebApplicationBuilder AddForwardedHeadersDefaults(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        ForwardedHeadersSettings settings = builder.Configuration.GetSection(ForwardedHeadersSettings.SectionName).Get<ForwardedHeadersSettings>() ?? new ForwardedHeadersSettings();
        bool knownNetworksOptional = builder.Environment.IsDevelopment()
            || string.Equals(Assembly.GetEntryAssembly()?.GetName().Name, OpenApiGeneratorAssemblyName, StringComparison.Ordinal);

        _ = builder.Services.AddOptions<ForwardedHeadersOptions>()
            .Configure(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
                options.ForwardLimit = settings.ForwardLimit;
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();

                foreach (string network in settings.KnownNetworks)
                {
                    options.KnownIPNetworks.Add(IPNetwork.Parse(network));
                }
            })
            .Validate(
                options => knownNetworksOptional || options.KnownIPNetworks.Count > 0,
                $"Configuration '{ForwardedHeadersSettings.SectionName}:KnownNetworks' must list the reverse proxy networks outside the Development environment.")
            .ValidateOnStart();

        return builder;
    }
}