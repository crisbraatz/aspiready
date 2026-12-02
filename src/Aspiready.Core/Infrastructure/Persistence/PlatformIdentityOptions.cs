using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Core.Infrastructure.Persistence;

public static class PlatformIdentityOptions
{
    private static readonly ServiceProvider Services = new ServiceCollection()
        .Configure<IdentityOptions>(Configure)
        .BuildServiceProvider();

    public static IServiceProvider ApplicationServices => Services;

    public static void Configure(IdentityOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
    }
}