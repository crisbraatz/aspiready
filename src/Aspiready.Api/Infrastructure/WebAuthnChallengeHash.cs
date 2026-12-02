using System.Buffers.Text;
using System.Text.Json;

using Aspiready.Core.Common.Security;

namespace Aspiready.Api.Infrastructure;

internal static class WebAuthnChallengeHash
{
    public static string? FromOptions(string optionsJson)
    {
        ArgumentException.ThrowIfNullOrEmpty(optionsJson);

        try
        {
            using JsonDocument options = JsonDocument.Parse(optionsJson);

            return HashOfChallenge(options.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string? FromCredential(string credentialJson)
    {
        ArgumentException.ThrowIfNullOrEmpty(credentialJson);

        try
        {
            using JsonDocument credential = JsonDocument.Parse(credentialJson);

            if (!TryGetProperty(credential.RootElement, "response", JsonValueKind.Object, out JsonElement response)
                || !TryGetProperty(response, "clientDataJSON", JsonValueKind.String, out JsonElement encodedClientData))
            {
                return null;
            }

            using JsonDocument clientData = JsonDocument.Parse(Base64Url.DecodeFromChars(encodedClientData.GetString()));

            return HashOfChallenge(clientData.RootElement);
        }
        catch (Exception exception) when (exception is JsonException or FormatException)
        {
            return null;
        }
    }

    private static string? HashOfChallenge(JsonElement container)
    {
        bool found = TryGetProperty(container, "challenge", JsonValueKind.String, out JsonElement challenge);
        string? value = found ? challenge.GetString() : null;

        return string.IsNullOrEmpty(value) ? null : TokenHasher.Hash(value);
    }

    private static bool TryGetProperty(JsonElement container, string name, JsonValueKind kind, out JsonElement value)
    {
        value = default;

        return container.ValueKind == JsonValueKind.Object && container.TryGetProperty(name, out value) && value.ValueKind == kind;
    }
}