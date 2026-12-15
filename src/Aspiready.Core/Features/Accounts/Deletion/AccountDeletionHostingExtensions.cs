using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Platform.Support;

using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Accounts.Deletion;

public static class AccountDeletionHostingExtensions
{
    public static TBuilder AddAccountDeletionDelivery<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddLocalizationSettings();
        _ = builder.AddSupportOptions();

        return builder;
    }
}