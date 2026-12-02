using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Accounts.Notifications;

public static class SecurityNotificationHostingExtensions
{
    public static TBuilder AddSecurityNotificationDelivery<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddLocalizationSettings();

        _ = builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection(SiteOptions.SectionName));
        _ = builder.Services.AddSingleton<SecurityNotificationEmailComposer>();

        return builder;
    }
}