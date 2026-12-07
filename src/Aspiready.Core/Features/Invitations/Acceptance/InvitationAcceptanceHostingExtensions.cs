using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Security;
using Aspiready.Core.Infrastructure.Identity;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Invitations.Acceptance;

public static class InvitationAcceptanceHostingExtensions
{
    public static IdentityBuilder AddInvitationAcceptance<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddLocalizationSettings();
        _ = builder.AddInvitationOptions();

        builder.Services.TryAddSingleton<InstallationSecretKey>();
        builder.Services.TryAddSingleton<ClientAddressHasher>();

        return builder.Services.AddPlatformIdentity();
    }
}