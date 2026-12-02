using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Accounts.Totp;

public static class TotpHostingExtensions
{
    public static TBuilder AddTotp<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddOptions<TotpOptions>()
            .Bind(builder.Configuration.GetSection(TotpOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.Issuer), "Totp__Issuer must not be empty.")
            .ValidateOnStart();

        builder.Services.TryAddScoped<TotpCodeVerifier>();

        return builder;
    }
}