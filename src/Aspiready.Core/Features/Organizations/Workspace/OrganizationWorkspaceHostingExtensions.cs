using Aspiready.Core.Features.Organizations.People;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Organizations.Workspace;

public static class OrganizationWorkspaceHostingExtensions
{
    public static TBuilder AddOrganizationWorkspace<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddScoped<OrganizationWorkspace>();
        _ = builder.Services.AddSingleton<OrganizationPeople>();

        return builder;
    }
}