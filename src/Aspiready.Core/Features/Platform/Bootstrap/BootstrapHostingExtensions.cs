using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform.Bootstrap.RunBootstrap;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Platform.Bootstrap;

public static class BootstrapHostingExtensions
{
    public static TBuilder AddBootstrap<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddLocalizationSettings();
        _ = builder.AddInvitationOptions();
        _ = builder.AddOrganizationOptions();

        _ = builder.Services.Configure<BootstrapOptions>(builder.Configuration.GetSection(BootstrapOptions.SectionName));
        _ = builder.Services.AddSingleton<PlatformDatabaseInitializer>();
        _ = builder.Services.AddSingleton<BootstrapRunner>();

        return builder;
    }
}