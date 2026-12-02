using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Invitations.Delivery;

public static class InvitationDeliveryHostingExtensions
{
    public static TBuilder AddInvitationDelivery<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddInvitationOptions();

        _ = builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection(SiteOptions.SectionName));
        _ = builder.Services.AddSingleton<InvitationEmailComposer>();

        return builder;
    }
}