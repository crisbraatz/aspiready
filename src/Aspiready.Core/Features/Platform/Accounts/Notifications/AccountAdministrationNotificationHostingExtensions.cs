using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Platform.Accounts.Notifications.SendAccountAdministrationNotificationEmail;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Platform.Accounts.Notifications;

public static class AccountAdministrationNotificationHostingExtensions
{
    public static TBuilder AddAccountAdministrationNotificationDelivery<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddLocalizationSettings();

        _ = builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection(SiteOptions.SectionName));
        _ = builder.Services.AddSingleton<AccountAdministrationNotificationEmailComposer>();

        return builder;
    }
}