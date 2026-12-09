using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Platform.Organizations.Notifications.SendOrganizationStatusNotificationEmail;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Platform.Organizations.Notifications;

public static class OrganizationStatusNotificationHostingExtensions
{
    public static TBuilder AddOrganizationStatusNotificationDelivery<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddLocalizationSettings();

        _ = builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection(SiteOptions.SectionName));
        _ = builder.Services.AddSingleton<OrganizationStatusNotificationEmailComposer>();

        return builder;
    }
}