using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Notes.Notifications.SendNoteDeletedEmail;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Notes.Notifications;

public static class NoteNotificationHostingExtensions
{
    public static TBuilder AddNoteNotificationDelivery<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddLocalizationSettings();

        _ = builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection(SiteOptions.SectionName));
        _ = builder.Services.AddSingleton<NoteDeletedEmailComposer>();

        return builder;
    }
}