using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace Aspiready.Api.Infrastructure.DataProtection;

internal sealed class AesGcmXmlDecryptor : IXmlDecryptor
{
    private static readonly XmlReaderSettings PlaintextReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
    };

    private readonly DataProtectionKeyRing _keyRing;

    public AesGcmXmlDecryptor(IServiceProvider services)
        : this(GetRequiredKeyRing(services))
    {
    }

    internal AesGcmXmlDecryptor(DataProtectionKeyRing keyRing)
    {
        ArgumentNullException.ThrowIfNull(keyRing);

        _keyRing = keyRing;
    }

    public XElement Decrypt(XElement encryptedElement)
    {
        ArgumentNullException.ThrowIfNull(encryptedElement);

        if (encryptedElement.Name != AesGcmXmlEncryptor.EncryptedKeyElementName)
        {
            throw new CryptographicException("The encrypted Data Protection key element is invalid.");
        }

        string? version = encryptedElement.Attribute(AesGcmXmlEncryptor.VersionAttributeName)?.Value;

        if (!string.Equals(version, DataProtectionKeyRing.FormatVersion, StringComparison.Ordinal))
        {
            throw new CryptographicException("The encrypted Data Protection key format version is not supported.");
        }

        string? keyId = encryptedElement.Attribute(AesGcmXmlEncryptor.KeyIdAttributeName)?.Value;

        if (string.IsNullOrWhiteSpace(keyId))
        {
            throw new CryptographicException("The encrypted Data Protection key is missing a key identifier.");
        }

        byte[] nonce = DecodeFixedLengthElement(encryptedElement, AesGcmXmlEncryptor.NonceElementName, AesGcmXmlEncryptor.NonceSizeBytes);
        byte[] ciphertext = DecodeCiphertextElement(encryptedElement);
        byte[] tag = DecodeFixedLengthElement(encryptedElement, AesGcmXmlEncryptor.TagElementName, AesGcmXmlEncryptor.TagSizeBytes);

        return _keyRing.TryGetKey(keyId, out DataProtectionKeyMaterial? key)
            ? DecryptElement(key, keyId, nonce, ciphertext, tag)
            : throw new CryptographicException($"Data Protection key encryption key '{keyId}' is not configured.");
    }

    private static DataProtectionKeyRing GetRequiredKeyRing(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services.GetRequiredService<DataProtectionKeyRing>();
    }

    private static XElement DecryptElement(
        DataProtectionKeyMaterial key,
        string keyId,
        byte[] nonce,
        byte[] ciphertext,
        byte[] tag)
    {
        byte[] associatedData = Encoding.UTF8.GetBytes(AesGcmXmlEncryptor.AssociatedDataPrefix + keyId);
        byte[] plaintextBytes = new byte[ciphertext.Length];

        try
        {
            using (AesGcm aesGcm = new(key.AsSpan(), AesGcmXmlEncryptor.TagSizeBytes))
            {
                aesGcm.Decrypt(nonce, ciphertext, tag, plaintextBytes, associatedData);
            }

            using MemoryStream plaintextStream = new(plaintextBytes, writable: false);
            using XmlReader reader = XmlReader.Create(plaintextStream, PlaintextReaderSettings);

            return XElement.Load(reader);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintextBytes);
        }
    }

    private static byte[] DecodeFixedLengthElement(XElement encryptedElement, string elementName, int expectedLength)
    {
        string? value = encryptedElement.Element(elementName)?.Value;

        if (string.IsNullOrEmpty(value))
        {
            throw new CryptographicException("The encrypted Data Protection key payload is invalid.");
        }

        byte[] buffer = new byte[expectedLength];

        return Convert.TryFromBase64String(value, buffer, out int bytesWritten) && bytesWritten == expectedLength
            ? buffer
            : throw new CryptographicException("The encrypted Data Protection key payload is invalid.");
    }

    private static byte[] DecodeCiphertextElement(XElement encryptedElement)
    {
        string? value = encryptedElement.Element(AesGcmXmlEncryptor.CiphertextElementName)?.Value;

        if (string.IsNullOrEmpty(value))
        {
            throw new CryptographicException("The encrypted Data Protection key payload is invalid.");
        }

        byte[] buffer = new byte[(value.Length * 3 / 4) + 3];

        return Convert.TryFromBase64String(value, buffer, out int bytesWritten) && bytesWritten > 0
            ? buffer[..bytesWritten]
            : throw new CryptographicException("The encrypted Data Protection key payload is invalid.");
    }
}