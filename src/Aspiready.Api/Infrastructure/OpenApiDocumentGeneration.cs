using System.Reflection;

using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Aspiready.Api.Infrastructure;

internal static class OpenApiDocumentGeneration
{
    private const string GeneratorAssemblyName = "GetDocument.Insider";

    private static readonly Dictionary<string, string?> PlaceholderSettings = new(StringComparer.Ordinal)
    {
        ["ConnectionStrings:platform"] = "Host=localhost;Database=platform",
        ["ConnectionStrings:postgres"] = "Host=localhost;Database=postgres",
        ["ConnectionStrings:rabbitmq"] = "amqp://localhost",
        ["ConnectionStrings:valkey"] = "localhost:6379",
        ["Storage:ServiceUrl"] = "http://localhost:9000",
        ["Storage:AccessKey"] = "placeholder",
        ["Storage:SecretKey"] = "placeholder",
        ["Passkeys:ServerDomain"] = "localhost",
        ["DataProtection:KeyEncryptionKey"] = CreatePlaceholderKey(),
    };

    public static bool IsRunning => string.Equals(Assembly.GetEntryAssembly()?.GetName().Name, GeneratorAssemblyName, StringComparison.Ordinal);

    public static WebApplicationBuilder UsePlaceholderSettings(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (IsRunning)
        {
            _ = builder.Configuration.AddInMemoryCollection(PlaceholderSettings);
        }

        return builder;
    }

    public static WebApplicationBuilder WithoutBackgroundServices(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (IsRunning)
        {
            _ = builder.Services.RemoveAll<IHostedService>();
        }

        return builder;
    }

    private static string CreatePlaceholderKey()
    {
        return Convert.ToBase64String([.. Enumerable.Range(1, 32).Select(static value => (byte)value)]);
    }
}