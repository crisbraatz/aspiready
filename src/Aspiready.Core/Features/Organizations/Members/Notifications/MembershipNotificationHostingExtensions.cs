using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Organizations.Members.Notifications.SendMembershipNotificationEmail;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Organizations.Members.Notifications;

public static class MembershipNotificationHostingExtensions
{
    public static TBuilder AddMembershipNotificationDelivery<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddLocalizationSettings();

        _ = builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection(SiteOptions.SectionName));
        _ = builder.Services.AddSingleton<MembershipNotificationEmailComposer>();

        return builder;
    }
}