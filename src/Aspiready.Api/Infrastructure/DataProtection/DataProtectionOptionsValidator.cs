using Microsoft.Extensions.Options;

namespace Aspiready.Api.Infrastructure.DataProtection;

internal sealed class DataProtectionOptionsValidator : IValidateOptions<DataProtectionOptions>
{
    public ValidateOptionsResult Validate(string? name, DataProtectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return DataProtectionKeyRing.Validate(options);
    }
}