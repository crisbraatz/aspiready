using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;

namespace Aspiready.Api.Infrastructure.DataProtection;

internal static class DataProtectionExtensions
{
    public static WebApplicationBuilder AddApiDataProtection(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddOptions<DataProtectionOptions>()
            .Bind(builder.Configuration.GetSection(DataProtectionOptions.SectionName))
            .ValidateOnStart();
        _ = builder.Services.AddSingleton<IValidateOptions<DataProtectionOptions>, DataProtectionOptionsValidator>();
        _ = builder.Services.AddSingleton(static serviceProvider =>
            DataProtectionKeyRing.Create(serviceProvider.GetRequiredService<IOptions<DataProtectionOptions>>().Value));

        _ = builder.Services.AddDataProtection()
            .SetApplicationName(IdentityExtensions.ApplicationName)
            .PersistKeysToDbContext<PlatformDbContext>();

        _ = builder.Services.AddOptions<KeyManagementOptions>()
            .PostConfigure<DataProtectionKeyRing>(static (options, keyRing) =>
            {
                options.XmlEncryptor = new AesGcmXmlEncryptor(keyRing);

                if (options.XmlRepository is null)
                {
                    throw new InvalidOperationException("Data Protection XmlRepository must be configured before applying strict encryption.");
                }

                if (options.XmlRepository is not StrictEncryptedXmlRepository)
                {
                    options.XmlRepository = new StrictEncryptedXmlRepository(options.XmlRepository);
                }
            });

        return builder;
    }
}