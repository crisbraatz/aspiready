using System.Security.Cryptography;

using Aspire.Hosting.Publishing;

namespace Aspiready.AppHost;

internal sealed class Base64KeyParameterDefault : ParameterDefault
{
    private readonly int _byteLength;

    public Base64KeyParameterDefault(int byteLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(byteLength, 0);
        _byteLength = byteLength;
    }

    public override string GetDefaultValue()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(_byteLength));
    }

    public override void WriteToManifest(ManifestPublishingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Writer.WriteStartObject("generate");
        context.Writer.WriteNumber("minLength", (_byteLength + 2) / 3 * 4);
        context.Writer.WriteEndObject();
    }
}