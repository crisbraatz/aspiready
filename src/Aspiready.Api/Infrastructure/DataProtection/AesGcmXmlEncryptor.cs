using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace Aspiready.Api.Infrastructure.DataProtection;

internal sealed class AesGcmXmlEncryptor(DataProtectionKeyRing keyRing) : IXmlEncryptor
{
    public const int NonceSizeBytes = 12;

    public const int TagSizeBytes = 16;

    public const string AssociatedDataPrefix = IdentityExtensions.ApplicationName + ":dataprotection:v" + DataProtectionKeyRing.FormatVersion + ":";

    public const string EncryptedKeyElementName = "encryptedKey";

    public const string VersionAttributeName = "version";

    public const string KeyIdAttributeName = "keyId";

    public const string NonceElementName = "nonce";

    public const string CiphertextElementName = "ciphertext";

    public const string TagElementName = "tag";

    private const int InitialPlaintextBufferBytes = 512;

    private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly XmlWriterSettings PlaintextWriterSettings = new()
    {
        Encoding = Utf8WithoutBom,
        OmitXmlDeclaration = true,
        CloseOutput = false,
    };

    private readonly DataProtectionKeyRing _keyRing = keyRing ?? throw new ArgumentNullException(nameof(keyRing));

    public EncryptedXmlInfo Encrypt(XElement plaintextElement)
    {
        ArgumentNullException.ThrowIfNull(plaintextElement);

        using MemoryStream plaintextStream = new(InitialPlaintextBufferBytes);
        byte[]? plaintextBytes = null;

        try
        {
            using (XmlWriter writer = XmlWriter.Create(plaintextStream, PlaintextWriterSettings))
            {
                plaintextElement.Save(writer);
            }

            plaintextBytes = plaintextStream.ToArray();

            DataProtectionKeyMaterial primaryKey = _keyRing.PrimaryKey;
            byte[] nonce = new byte[NonceSizeBytes];
            byte[] ciphertext = new byte[plaintextBytes.Length];
            byte[] tag = new byte[TagSizeBytes];
            byte[] associatedData = Encoding.UTF8.GetBytes(AssociatedDataPrefix + primaryKey.KeyId);

            RandomNumberGenerator.Fill(nonce);

            using (AesGcm aesGcm = new(primaryKey.AsSpan(), TagSizeBytes))
            {
                aesGcm.Encrypt(nonce, plaintextBytes, ciphertext, tag, associatedData);
            }

            XElement encryptedElement = new(
                EncryptedKeyElementName,
                new XAttribute(VersionAttributeName, DataProtectionKeyRing.FormatVersion),
                new XAttribute(KeyIdAttributeName, primaryKey.KeyId),
                new XElement(NonceElementName, Convert.ToBase64String(nonce)),
                new XElement(CiphertextElementName, Convert.ToBase64String(ciphertext)),
                new XElement(TagElementName, Convert.ToBase64String(tag)));

            return new EncryptedXmlInfo(encryptedElement, typeof(AesGcmXmlDecryptor));
        }
        finally
        {
            if (plaintextBytes is not null)
            {
                CryptographicOperations.ZeroMemory(plaintextBytes);
            }

            if (plaintextStream.TryGetBuffer(out ArraySegment<byte> backingBuffer) && backingBuffer.Array is not null)
            {
                CryptographicOperations.ZeroMemory(backingBuffer.Array);
            }
        }
    }
}