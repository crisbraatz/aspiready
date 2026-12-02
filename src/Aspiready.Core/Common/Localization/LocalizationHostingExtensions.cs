using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Common.Localization;

public static class LocalizationHostingExtensions
{
    public static TBuilder AddLocalizationSettings<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddOptions<LocalizationOptions>()
            .Bind(builder.Configuration.GetSection(LocalizationOptions.SectionName))
            .Validate(options => LocalizationMode.IsSupported(options.Mode), "Localization__Mode must be single or multi.")
            .Validate(options => SupportedLanguage.IsSupported(options.Language), "Localization__Language must be one of en, pt-BR, es.")
            .ValidateOnStart();

        return builder;
    }
}