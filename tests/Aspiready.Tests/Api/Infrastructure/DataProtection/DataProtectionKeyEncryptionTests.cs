extern alias ApiAssembly;

using System.Security.Cryptography;
using System.Xml.Linq;

using ApiAssembly::Aspiready.Api.Infrastructure.DataProtection;

using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Api.Infrastructure.DataProtection;

[Trait("Category", "Unit")]
public sealed class DataProtectionKeyEncryptionTests
{
    private const string PlaintextSecret = "super-secret-master-key-material-value";

    private const string TrustedDeserializerType = "Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel.AuthenticatedEncryptorDescriptorDeserializer, Microsoft.AspNetCore.DataProtection, Version=10.0.0.0, Culture=neutral, PublicKeyToken=adb9793829ddae60";

    private static readonly XNamespace DataProtectionNamespace = XNamespace.Get("http://schemas.asp.net/2015/03/dataProtection");

    [Fact]
    public void RoundTripEncryptsWithUniqueNoncesAndHidesPlaintext()
    {
        using DataProtectionKeyRing keyRing = CreateKeyRing(GenerateKey());
        AesGcmXmlEncryptor encryptor = new(keyRing);
        AesGcmXmlDecryptor decryptor = new(keyRing);
        XElement plaintext = CreatePlaintextMasterKeyElement();

        EncryptedXmlInfo first = encryptor.Encrypt(plaintext);
        EncryptedXmlInfo second = encryptor.Encrypt(plaintext);

        Assert.Equal(typeof(AesGcmXmlDecryptor), first.DecryptorType);
        Assert.Equal(typeof(AesGcmXmlDecryptor), second.DecryptorType);

        string firstXml = first.EncryptedElement.ToString(SaveOptions.DisableFormatting);
        string secondXml = second.EncryptedElement.ToString(SaveOptions.DisableFormatting);
        Assert.DoesNotContain("masterKey", firstXml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(PlaintextSecret, firstXml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("masterKey", secondXml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(PlaintextSecret, secondXml, StringComparison.OrdinalIgnoreCase);

        AssertEncryptedElementShape(first.EncryptedElement, keyRing.PrimaryKey.KeyId, out byte[] firstNonce, out byte[] firstTag);
        AssertEncryptedElementShape(second.EncryptedElement, keyRing.PrimaryKey.KeyId, out byte[] secondNonce, out byte[] secondTag);
        Assert.False(firstNonce.SequenceEqual(secondNonce));
        Assert.False(firstTag.SequenceEqual(secondTag));
        Assert.NotEqual(
            first.EncryptedElement.Element(AesGcmXmlEncryptor.CiphertextElementName)!.Value,
            second.EncryptedElement.Element(AesGcmXmlEncryptor.CiphertextElementName)!.Value,
            StringComparer.Ordinal);

        Assert.True(XNode.DeepEquals(plaintext, decryptor.Decrypt(first.EncryptedElement)));
        Assert.True(XNode.DeepEquals(plaintext, decryptor.Decrypt(second.EncryptedElement)));
    }

    [Fact]
    public void TamperingWithCiphertextNonceTagOrKeyIdFailsDecryption()
    {
        string primaryKey = GenerateKey();
        string secondaryKey = GenerateKey();
        using DataProtectionKeyRing secondaryRing = CreateKeyRing(secondaryKey);
        using DataProtectionKeyRing keyRing = CreateKeyRing(primaryKey, secondaryKey);
        AesGcmXmlEncryptor encryptor = new(keyRing);
        AesGcmXmlDecryptor decryptor = new(keyRing);
        XElement encrypted = encryptor.Encrypt(CreatePlaintextMasterKeyElement()).EncryptedElement;

        XElement tamperedCiphertext = new(encrypted);
        FlipFirstByte(tamperedCiphertext, AesGcmXmlEncryptor.CiphertextElementName);
        _ = Assert.ThrowsAny<CryptographicException>(() => decryptor.Decrypt(tamperedCiphertext));

        XElement tamperedNonce = new(encrypted);
        FlipFirstByte(tamperedNonce, AesGcmXmlEncryptor.NonceElementName);
        _ = Assert.ThrowsAny<CryptographicException>(() => decryptor.Decrypt(tamperedNonce));

        XElement tamperedTag = new(encrypted);
        FlipFirstByte(tamperedTag, AesGcmXmlEncryptor.TagElementName);
        _ = Assert.ThrowsAny<CryptographicException>(() => decryptor.Decrypt(tamperedTag));

        XElement tamperedKnownKeyId = new(encrypted);
        tamperedKnownKeyId.SetAttributeValue(AesGcmXmlEncryptor.KeyIdAttributeName, secondaryRing.PrimaryKey.KeyId);
        _ = Assert.ThrowsAny<CryptographicException>(() => decryptor.Decrypt(tamperedKnownKeyId));

        XElement tamperedUnknownKeyId = new(encrypted);
        tamperedUnknownKeyId.SetAttributeValue(AesGcmXmlEncryptor.KeyIdAttributeName, "0000000000000000");
        _ = Assert.ThrowsAny<CryptographicException>(() => decryptor.Decrypt(tamperedUnknownKeyId));

        XElement tamperedVersion = new(encrypted);
        tamperedVersion.SetAttributeValue(AesGcmXmlEncryptor.VersionAttributeName, "2");
        _ = Assert.ThrowsAny<CryptographicException>(() => decryptor.Decrypt(tamperedVersion));
    }

    [Fact]
    public void RotationDecryptsKeysEncryptedWithPreviousKeyAndEncryptsNewKeysWithPrimary()
    {
        string firstKey = GenerateKey();
        string secondKey = GenerateKey();
        XElement plaintext = CreatePlaintextMasterKeyElement();

        using DataProtectionKeyRing initialRing = CreateKeyRing(firstKey);
        AesGcmXmlEncryptor initialEncryptor = new(initialRing);
        EncryptedXmlInfo encryptedWithFirst = initialEncryptor.Encrypt(plaintext);

        using DataProtectionKeyRing rotatedRing = CreateKeyRing(secondKey, firstKey);
        AesGcmXmlEncryptor rotatedEncryptor = new(rotatedRing);
        AesGcmXmlDecryptor rotatedDecryptor = new(rotatedRing);

        XElement decryptedFromPrevious = rotatedDecryptor.Decrypt(encryptedWithFirst.EncryptedElement);
        Assert.True(XNode.DeepEquals(plaintext, decryptedFromPrevious));

        EncryptedXmlInfo encryptedWithSecond = rotatedEncryptor.Encrypt(plaintext);
        Assert.Equal(rotatedRing.PrimaryKey.KeyId, encryptedWithSecond.EncryptedElement.Attribute(AesGcmXmlEncryptor.KeyIdAttributeName)?.Value);
        Assert.NotEqual(initialRing.PrimaryKey.KeyId, rotatedRing.PrimaryKey.KeyId, StringComparer.Ordinal);
        Assert.True(XNode.DeepEquals(plaintext, rotatedDecryptor.Decrypt(encryptedWithSecond.EncryptedElement)));

        using DataProtectionKeyRing retiredRing = CreateKeyRing(secondKey);
        AesGcmXmlDecryptor retiredDecryptor = new(retiredRing);
        CryptographicException missingKeyException = Assert.Throws<CryptographicException>(() => retiredDecryptor.Decrypt(encryptedWithFirst.EncryptedElement));

        Assert.Contains(initialRing.PrimaryKey.KeyId, missingKeyException.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(firstKey, missingKeyException.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(secondKey, missingKeyException.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(PlaintextSecret, missingKeyException.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidationRejectsMissingInvalidWrongLengthAllZeroAndMalformedPreviousKeys()
    {
        string validPrimary = GenerateKey();
        string validPrevious = GenerateKey();
        string shortKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        string longKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(33));
        string zeroKey = Convert.ToBase64String(new byte[DataProtectionKeyRing.KeySizeBytes]);

        AssertValidationSucceeds(validPrimary, string.Empty);
        AssertValidationSucceeds(validPrimary, validPrevious);

        AssertValidationFails(string.Empty, string.Empty, "DataProtection:KeyEncryptionKey");
        AssertValidationFails("not-valid-base64!!!", string.Empty, "DataProtection:KeyEncryptionKey", "not-valid-base64!!!");
        AssertValidationFails($" {validPrimary} ", string.Empty, "DataProtection:KeyEncryptionKey", validPrimary);
        AssertValidationFails(shortKey, string.Empty, "DataProtection:KeyEncryptionKey", shortKey);
        AssertValidationFails(longKey, string.Empty, "DataProtection:KeyEncryptionKey", longKey);
        AssertValidationFails(zeroKey, string.Empty, "DataProtection:KeyEncryptionKey", zeroKey);

        AssertValidationFails(validPrimary, ",", "DataProtection:PreviousKeyEncryptionKeys");
        AssertValidationFails(validPrimary, $"{validPrevious},", "DataProtection:PreviousKeyEncryptionKeys", validPrevious);
        AssertValidationFails(validPrimary, $",{validPrevious}", "DataProtection:PreviousKeyEncryptionKeys", validPrevious);
        AssertValidationFails(validPrimary, $"{validPrevious},not-valid-base64", "DataProtection:PreviousKeyEncryptionKeys", validPrevious, "not-valid-base64");
        AssertValidationFails(validPrimary, $"{validPrevious}, {validPrimary}", "DataProtection:PreviousKeyEncryptionKeys", validPrevious, validPrimary);
        AssertValidationFails(validPrimary, shortKey, "DataProtection:PreviousKeyEncryptionKeys", shortKey);
        AssertValidationFails(validPrimary, zeroKey, "DataProtection:PreviousKeyEncryptionKeys", zeroKey);
    }

    [Fact]
    public void StrictEncryptedXmlRepositoryAllowsEncryptedKeyAndRevocationElements()
    {
        using DataProtectionKeyRing keyRing = CreateKeyRing(GenerateKey());
        AesGcmXmlEncryptor encryptor = new(keyRing);
        EncryptedXmlInfo encryptedInfo = encryptor.Encrypt(CreatePlaintextMasterKeyElement());
        InMemoryXmlRepository inner = new();
        StrictEncryptedXmlRepository repository = new(inner);

        XElement validKey = CreateEncryptedKeyDocument(typeof(AesGcmXmlDecryptor).AssemblyQualifiedName!, encryptedInfo.EncryptedElement);
        XElement revocation = new(
            "revocation",
            new XAttribute("version", "1"),
            new XElement("revocationDate", "2026-12-01T12:00:00Z"),
            new XElement("key", new XAttribute("id", Guid.NewGuid().ToString("D"))));

        repository.StoreElement(validKey, "key-1");
        repository.StoreElement(revocation, "revocation-1");

        IReadOnlyCollection<XElement> loaded = repository.GetAllElements();

        Assert.Equal(2, loaded.Count);
        Assert.Contains(loaded, element => XNode.DeepEquals(validKey, element));
        Assert.Contains(loaded, element => XNode.DeepEquals(revocation, element));
    }

    [Fact]
    public void StrictEncryptedXmlRepositoryRejectsPlaintextOrUntrustedKeyOnStoreAndLoad()
    {
        using DataProtectionKeyRing keyRing = CreateKeyRing(GenerateKey());
        AesGcmXmlEncryptor encryptor = new(keyRing);
        EncryptedXmlInfo encryptedInfo = encryptor.Encrypt(CreatePlaintextMasterKeyElement());

        XElement plaintextKey = new(
            "key",
            new XAttribute("id", Guid.NewGuid().ToString("D")),
            new XAttribute("version", "1"),
            new XElement("descriptor", new XElement("descriptor", CreatePlaintextMasterKeyElement())));

        XElement missingEncryptedSecretKey = new(
            "key",
            new XAttribute("id", Guid.NewGuid().ToString("D")),
            new XAttribute("version", "1"),
            new XElement("descriptor", new XElement("descriptor", new XElement("encryption", new XAttribute("algorithm", "AES_256_CBC")))));

        XElement untrustedDecryptorKey = CreateEncryptedKeyDocument(
            typeof(NullXmlDecryptor).AssemblyQualifiedName!,
            new XElement(encryptedInfo.EncryptedElement));

        AssertStrictRepositoryRejects(plaintextKey);
        AssertStrictRepositoryRejects(missingEncryptedSecretKey);
        AssertStrictRepositoryRejects(untrustedDecryptorKey);
        AssertStrictRepositoryRejects(CreateDecoyDescriptorBypassKey(encryptedInfo.EncryptedElement));
        AssertStrictRepositoryRejects(CreateSiblingDescriptorKey(encryptedInfo.EncryptedElement));
        AssertStrictRepositoryRejects(CreateWrongNamespaceEncryptedSecretKey(encryptedInfo.EncryptedElement));
        AssertStrictRepositoryRejects(CreateUntrustedDeserializerKey(encryptedInfo.EncryptedElement));
        AssertStrictRepositoryRejects(CreateMultipleEncryptedKeyChildrenKey(encryptedInfo.EncryptedElement));
    }

    [Fact]
    public void DisposingKeyRingZeroesKeyMaterialAndRejectsFurtherUse()
    {
        string primaryKey = GenerateKey();
        string previousKey = GenerateKey();
        using DataProtectionKeyRing previousLookupRing = CreateKeyRing(previousKey);
        DataProtectionKeyRing keyRing = CreateKeyRing(primaryKey, previousKey);
        DataProtectionKeyMaterial primaryMaterial = keyRing.PrimaryKey;
        Assert.True(keyRing.TryGetKey(previousLookupRing.PrimaryKey.KeyId, out DataProtectionKeyMaterial? previousMaterial));

        ReadOnlySpan<byte> primarySpanBeforeDispose = primaryMaterial.AsSpan();
        ReadOnlySpan<byte> previousSpanBeforeDispose = previousMaterial.AsSpan();
        Assert.Equal(Convert.FromBase64String(primaryKey), primarySpanBeforeDispose.ToArray());
        Assert.Equal(Convert.FromBase64String(previousKey), previousSpanBeforeDispose.ToArray());

        keyRing.Dispose();

        Assert.All(primarySpanBeforeDispose.ToArray(), static value => Assert.Equal((byte)0, value));
        Assert.All(previousSpanBeforeDispose.ToArray(), static value => Assert.Equal((byte)0, value));
        _ = Assert.Throws<ObjectDisposedException>(() => primaryMaterial.AsSpan().Length);
        _ = Assert.Throws<ObjectDisposedException>(() => previousMaterial.AsSpan().Length);
        _ = Assert.Throws<ObjectDisposedException>(() => keyRing.TryGetKey(primaryMaterial.KeyId, out _));
    }

    private static string GenerateKey()
    {
        byte[] keyBytes = RandomNumberGenerator.GetBytes(DataProtectionKeyRing.KeySizeBytes);
        keyBytes[0] |= 1;

        return Convert.ToBase64String(keyBytes);
    }

    private static DataProtectionKeyRing CreateKeyRing(string primaryKey, string previousKeys = "")
    {
        return DataProtectionKeyRing.Create(new DataProtectionOptions
        {
            KeyEncryptionKey = primaryKey,
            PreviousKeyEncryptionKeys = previousKeys,
        });
    }

    private static XElement CreatePlaintextMasterKeyElement()
    {
        return new XElement(
            "masterKey",
            new XAttribute("requiresEncryption", "true"),
            new XElement("value", PlaintextSecret));
    }

    private static XElement CreateEncryptedKeyDocument(string decryptorType, XElement encryptedPayload)
    {
        return new XElement(
            "key",
            new XAttribute("id", Guid.NewGuid().ToString("D")),
            new XAttribute("version", "1"),
            new XElement(
                "descriptor",
                new XAttribute("deserializerType", TrustedDeserializerType),
                new XElement(
                    "descriptor",
                    new XElement(
                        DataProtectionNamespace + "encryptedSecret",
                        new XAttribute("decryptorType", decryptorType),
                        encryptedPayload))));
    }

    private static XElement CreateDecoyDescriptorBypassKey(XElement encryptedPayload)
    {
        XNamespace decoyNamespace = XNamespace.Get("urn:decoy");

        return new XElement(
            "key",
            new XAttribute("id", Guid.NewGuid().ToString("D")),
            new XAttribute("version", "1"),
            new XElement(
                decoyNamespace + "descriptor",
                new XElement(
                    DataProtectionNamespace + "encryptedSecret",
                    new XAttribute("decryptorType", typeof(AesGcmXmlDecryptor).AssemblyQualifiedName!),
                    new XElement(encryptedPayload))),
            new XElement(
                "descriptor",
                new XAttribute("deserializerType", TrustedDeserializerType),
                new XElement(
                    "descriptor",
                    new XElement(
                        DataProtectionNamespace + "encryptedSecret",
                        new XAttribute("decryptorType", "Microsoft.AspNetCore.DataProtection.XmlEncryption.DpapiXmlDecryptor, Microsoft.AspNetCore.DataProtection"),
                        new XElement(encryptedPayload)))));
    }

    private static XElement CreateSiblingDescriptorKey(XElement encryptedPayload)
    {
        return new XElement(
            "key",
            new XAttribute("id", Guid.NewGuid().ToString("D")),
            new XAttribute("version", "1"),
            new XElement(
                "descriptor",
                new XAttribute("deserializerType", TrustedDeserializerType),
                new XElement(
                    DataProtectionNamespace + "encryptedSecret",
                    new XAttribute("decryptorType", typeof(AesGcmXmlDecryptor).AssemblyQualifiedName!),
                    new XElement(encryptedPayload))),
            new XElement(
                "descriptor",
                new XAttribute("deserializerType", TrustedDeserializerType)));
    }

    private static XElement CreateWrongNamespaceEncryptedSecretKey(XElement encryptedPayload)
    {
        return new XElement(
            "key",
            new XAttribute("id", Guid.NewGuid().ToString("D")),
            new XAttribute("version", "1"),
            new XElement(
                "descriptor",
                new XAttribute("deserializerType", TrustedDeserializerType),
                new XElement(
                    "encryptedSecret",
                    new XAttribute("decryptorType", typeof(AesGcmXmlDecryptor).AssemblyQualifiedName!),
                    new XElement(encryptedPayload))));
    }

    private static XElement CreateUntrustedDeserializerKey(XElement encryptedPayload)
    {
        return new XElement(
            "key",
            new XAttribute("id", Guid.NewGuid().ToString("D")),
            new XAttribute("version", "1"),
            new XElement(
                "descriptor",
                new XAttribute("deserializerType", "Custom.UntrustedDeserializer, CustomAssembly"),
                new XElement(
                    DataProtectionNamespace + "encryptedSecret",
                    new XAttribute("decryptorType", typeof(AesGcmXmlDecryptor).AssemblyQualifiedName!),
                    new XElement(encryptedPayload))));
    }

    private static XElement CreateMultipleEncryptedKeyChildrenKey(XElement encryptedPayload)
    {
        return new XElement(
            "key",
            new XAttribute("id", Guid.NewGuid().ToString("D")),
            new XAttribute("version", "1"),
            new XElement(
                "descriptor",
                new XAttribute("deserializerType", TrustedDeserializerType),
                new XElement(
                    DataProtectionNamespace + "encryptedSecret",
                    new XAttribute("decryptorType", typeof(AesGcmXmlDecryptor).AssemblyQualifiedName!),
                    new XElement(encryptedPayload),
                    new XElement("extra"))));
    }

    private static void AssertEncryptedElementShape(
        XElement encryptedElement,
        string expectedKeyId,
        out byte[] nonce,
        out byte[] tag)
    {
        Assert.Equal(AesGcmXmlEncryptor.EncryptedKeyElementName, encryptedElement.Name.LocalName);
        Assert.Equal(DataProtectionKeyRing.FormatVersion, encryptedElement.Attribute(AesGcmXmlEncryptor.VersionAttributeName)?.Value);
        Assert.Equal(expectedKeyId, encryptedElement.Attribute(AesGcmXmlEncryptor.KeyIdAttributeName)?.Value);

        nonce = Convert.FromBase64String(encryptedElement.Element(AesGcmXmlEncryptor.NonceElementName)!.Value);
        tag = Convert.FromBase64String(encryptedElement.Element(AesGcmXmlEncryptor.TagElementName)!.Value);
        byte[] ciphertext = Convert.FromBase64String(encryptedElement.Element(AesGcmXmlEncryptor.CiphertextElementName)!.Value);

        Assert.Equal(AesGcmXmlEncryptor.NonceSizeBytes, nonce.Length);
        Assert.Equal(AesGcmXmlEncryptor.TagSizeBytes, tag.Length);
        Assert.NotEmpty(ciphertext);
    }

    private static void FlipFirstByte(XElement encryptedElement, string childElementName)
    {
        XElement child = encryptedElement.Element(childElementName)!;
        byte[] bytes = Convert.FromBase64String(child.Value);
        bytes[0] ^= 0xFF;
        child.Value = Convert.ToBase64String(bytes);
    }

    private static void AssertValidationSucceeds(string primaryKey, string previousKeys)
    {
        DataProtectionOptionsValidator validator = new();
        ValidateOptionsResult result = validator.Validate(
            Options.DefaultName,
            new DataProtectionOptions
            {
                KeyEncryptionKey = primaryKey,
                PreviousKeyEncryptionKeys = previousKeys,
            });

        Assert.True(result.Succeeded);
    }

    private static void AssertValidationFails(
        string primaryKey,
        string previousKeys,
        string expectedSettingName,
        params string[] forbiddenSecrets)
    {
        DataProtectionOptionsValidator validator = new();
        ValidateOptionsResult result = validator.Validate(
            Options.DefaultName,
            new DataProtectionOptions
            {
                KeyEncryptionKey = primaryKey,
                PreviousKeyEncryptionKeys = previousKeys,
            });

        Assert.True(result.Failed);
        Assert.NotNull(result.FailureMessage);
        Assert.Contains(expectedSettingName, result.FailureMessage, StringComparison.Ordinal);

        foreach (string secret in forbiddenSecrets)
        {
            Assert.DoesNotContain(secret, result.FailureMessage, StringComparison.Ordinal);
        }
    }

    private static void AssertStrictRepositoryRejects(XElement invalidKey)
    {
        InMemoryXmlRepository storeInner = new();
        StrictEncryptedXmlRepository storeRepository = new(storeInner);

        _ = Assert.Throws<CryptographicException>(() => storeRepository.StoreElement(invalidKey, "bad-key"));
        Assert.Empty(storeInner.GetAllElements());

        InMemoryXmlRepository loadInner = new();
        loadInner.StoreElement(invalidKey, "bad-key");
        StrictEncryptedXmlRepository loadRepository = new(loadInner);

        _ = Assert.Throws<CryptographicException>(loadRepository.GetAllElements);
    }

    private sealed class InMemoryXmlRepository : IXmlRepository
    {
        private readonly List<XElement> _elements = [];

        public IReadOnlyCollection<XElement> GetAllElements()
        {
            return _elements.AsReadOnly();
        }

        public void StoreElement(XElement element, string friendlyName)
        {
            _elements.Add(new XElement(element));
        }
    }
}