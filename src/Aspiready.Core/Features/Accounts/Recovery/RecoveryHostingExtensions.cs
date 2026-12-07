using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Security;

using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Accounts.Recovery;

public static class RecoveryHostingExtensions
{
    public static TBuilder AddRecovery<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<InstallationSecretKey>();
        builder.Services.TryAddSingleton<EmailAddressHasher>();

        return builder;
    }

    public static TBuilder AddRecoveryCodeDelivery<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddLocalizationSettings();

        return builder;
    }
}