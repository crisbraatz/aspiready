using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

using Microsoft.Extensions.Options;

namespace Aspiready.Api.Infrastructure.DataProtection;

internal sealed class DataProtectionKeyRing : IDisposable
{
    public const int KeySizeBytes = 32;

    public const string FormatVersion = "1";

    private const string KeyEncryptionKeySettingName = $"{DataProtectionOptions.SectionName}:KeyEncryptionKey";

    private const string PreviousKeyEncryptionKeysSettingName = $"{DataProtectionOptions.SectionName}:PreviousKeyEncryptionKeys";

    private readonly Dictionary<string, DataProtectionKeyMaterial> _keysById;
    private int _disposed;

    private DataProtectionKeyRing(
        DataProtectionKeyMaterial primaryKey,
        Dictionary<string, DataProtectionKeyMaterial> keysById)
    {
        PrimaryKey = primaryKey;
        _keysById = keysById;
    }

    public DataProtectionKeyMaterial PrimaryKey { get; }

    public static ValidateOptionsResult Validate(DataProtectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (string.IsNullOrEmpty(options.KeyEncryptionKey))
        {
            failures.Add($"Configuration '{KeyEncryptionKeySettingName}' is required and must be a valid Base64-encoded 32-byte key.");
        }
        else if (TryParseKeyBytes(options.KeyEncryptionKey, KeyEncryptionKeySettingName, out byte[]? primaryKeyBytes, out string? primaryFailure))
        {
            CryptographicOperations.ZeroMemory(primaryKeyBytes);
        }
        else
        {
            failures.Add(primaryFailure);
        }

        ValidatePreviousKeys(options.PreviousKeyEncryptionKeys, failures);

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }

    public static DataProtectionKeyRing Create(DataProtectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!TryParseKeyBytes(options.KeyEncryptionKey, KeyEncryptionKeySettingName, out byte[]? primaryKeyBytes, out string? primaryFailure))
        {
            throw new InvalidOperationException(primaryFailure);
        }

        DataProtectionKeyMaterial primaryKey = CreateKeyMaterialAndZeroSource(primaryKeyBytes);
        Dictionary<string, DataProtectionKeyMaterial> keysById = new(StringComparer.Ordinal)
        {
            [primaryKey.KeyId] = primaryKey,
        };

        try
        {
            AddPreviousKeys(options.PreviousKeyEncryptionKeys, keysById);
        }
        catch
        {
            DisposeKeys(keysById.Values);
            throw;
        }

        return new DataProtectionKeyRing(primaryKey, keysById);
    }

    public bool TryGetKey(string keyId, [NotNullWhen(true)] out DataProtectionKeyMaterial? key)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentException.ThrowIfNullOrEmpty(keyId);

        return _keysById.TryGetValue(keyId, out key);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        DisposeKeys(_keysById.Values);
    }

    private static void ValidatePreviousKeys(string? previousKeyEncryptionKeys, List<string> failures)
    {
        if (string.IsNullOrEmpty(previousKeyEncryptionKeys))
        {
            return;
        }

        foreach (string segment in previousKeyEncryptionKeys.Split(','))
        {
            if (TryParseKeyBytes(segment, PreviousKeyEncryptionKeysSettingName, out byte[]? previousKeyBytes, out string? previousFailure))
            {
                CryptographicOperations.ZeroMemory(previousKeyBytes);
                continue;
            }

            failures.Add(previousFailure);
            return;
        }
    }

    private static void AddPreviousKeys(
        string? previousKeyEncryptionKeys,
        Dictionary<string, DataProtectionKeyMaterial> keysById)
    {
        if (string.IsNullOrEmpty(previousKeyEncryptionKeys))
        {
            return;
        }

        foreach (string segment in previousKeyEncryptionKeys.Split(','))
        {
            if (!TryParseKeyBytes(segment, PreviousKeyEncryptionKeysSettingName, out byte[]? previousKeyBytes, out string? failureMessage))
            {
                throw new InvalidOperationException(failureMessage);
            }

            DataProtectionKeyMaterial material = CreateKeyMaterialAndZeroSource(previousKeyBytes);

            if (!keysById.TryAdd(material.KeyId, material))
            {
                material.Dispose();
            }
        }
    }

    private static DataProtectionKeyMaterial CreateKeyMaterialAndZeroSource(byte[] keyBytes)
    {
        try
        {
            return new DataProtectionKeyMaterial(keyBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyBytes);
        }
    }

    private static void DisposeKeys(IEnumerable<DataProtectionKeyMaterial> keys)
    {
        foreach (DataProtectionKeyMaterial key in keys)
        {
            key.Dispose();
        }
    }

    private static bool TryParseKeyBytes(
        string? encodedKey,
        string settingName,
        [NotNullWhen(true)] out byte[]? keyBytes,
        [NotNullWhen(false)] out string? failureMessage)
    {
        keyBytes = null;

        if (string.IsNullOrEmpty(encodedKey))
        {
            failureMessage = $"Configuration '{settingName}' must contain non-empty Base64-encoded 32-byte keys.";
            return false;
        }

        if (ContainsWhitespace(encodedKey))
        {
            failureMessage = $"Configuration '{settingName}' must contain valid Base64-encoded 32-byte keys without whitespace.";
            return false;
        }

        byte[] decoded = new byte[KeySizeBytes];

        if (!Convert.TryFromBase64String(encodedKey, decoded, out int bytesWritten) || bytesWritten != KeySizeBytes)
        {
            CryptographicOperations.ZeroMemory(decoded);
            failureMessage = $"Configuration '{settingName}' must contain valid Base64-encoded 32-byte keys.";
            return false;
        }

        if (IsAllZero(decoded))
        {
            CryptographicOperations.ZeroMemory(decoded);
            failureMessage = $"Configuration '{settingName}' must not contain an all-zero key.";
            return false;
        }

        keyBytes = decoded;
        failureMessage = null;
        return true;
    }

    private static bool ContainsWhitespace(string value)
    {
        foreach (char character in value)
        {
            if (char.IsWhiteSpace(character))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAllZero(ReadOnlySpan<byte> bytes)
    {
        byte accumulator = 0;

        foreach (byte value in bytes)
        {
            accumulator |= value;
        }

        return accumulator == 0;
    }
}