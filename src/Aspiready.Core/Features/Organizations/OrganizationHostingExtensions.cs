using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Organizations;

public static class OrganizationHostingExtensions
{
    public static TBuilder AddOrganizationOptions<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddOptions<OrganizationOptions>()
            .Bind(builder.Configuration.GetSection(OrganizationOptions.SectionName))
            .ValidateOnStart();

        return builder;
    }
}