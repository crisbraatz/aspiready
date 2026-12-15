using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Platform.Support;

using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Accounts.Email;

public static class EmailChangeHostingExtensions
{
    public static TBuilder AddEmailChangeDelivery<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddLocalizationSettings();
        _ = builder.AddSupportOptions();

        return builder;
    }
}