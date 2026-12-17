using System.Security.Cryptography;
using System.Xml.Linq;

using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Aspiready.Api.Infrastructure.DataProtection;

internal sealed class StrictEncryptedXmlRepository(IXmlRepository innerRepository) : IXmlRepository
{
    private const string MasterKeyElementName = "masterKey";

    private const string DescriptorLocalName = "descriptor";

    private const string EncryptedSecretLocalName = "encryptedSecret";

    private const string DeserializerTypeAttributeName = "deserializerType";

    private const string DecryptorTypeAttributeName = "decryptorType";

    private const string TrustedDeserializerTypeName = "Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel.AuthenticatedEncryptorDescriptorDeserializer";

    private const string TrustedDeserializerAssemblyName = "Microsoft.AspNetCore.DataProtection";

    private const string UntrustedKeyMessage = "An unencrypted or untrusted Data Protection key was found in the key ring.";

    private static readonly XNamespace DataProtectionNamespace = XNamespace.Get("http://schemas.asp.net/2015/03/dataProtection");

    private static readonly XName KeyElementName = XName.Get("key");

    private static readonly XName RevocationElementName = XName.Get("revocation");

    private static readonly XName DescriptorElementName = XName.Get(DescriptorLocalName);

    private static readonly XName EncryptedSecretElementName = DataProtectionNamespace + EncryptedSecretLocalName;

    private static readonly XName EncryptedKeyElementName = XName.Get(AesGcmXmlEncryptor.EncryptedKeyElementName);

    private static readonly string TrustedDecryptorTypeName = typeof(AesGcmXmlDecryptor).FullName
        ?? throw new InvalidOperationException("AesGcmXmlDecryptor full name is unavailable.");

    private static readonly string TrustedDecryptorAssemblyName = typeof(AesGcmXmlDecryptor).Assembly.GetName().Name
        ?? throw new InvalidOperationException("AesGcmXmlDecryptor assembly name is unavailable.");

    private readonly IXmlRepository _innerRepository = innerRepository ?? throw new ArgumentNullException(nameof(innerRepository));

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        IReadOnlyCollection<XElement> elements = _innerRepository.GetAllElements();

        foreach (XElement element in elements)
        {
            EnsureTrustedElement(element);
        }

        return elements;
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        ArgumentNullException.ThrowIfNull(element);

        EnsureTrustedElement(element);
        _innerRepository.StoreElement(element, friendlyName);
    }

    private static void EnsureTrustedElement(XElement element)
    {
        if (element.Name == RevocationElementName)
        {
            return;
        }

        if (element.Name != KeyElementName)
        {
            throw new CryptographicException(UntrustedKeyMessage);
        }

        if (element.Descendants().Any(static descendant => string.Equals(descendant.Name.LocalName, MasterKeyElementName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new CryptographicException(UntrustedKeyMessage);
        }

        XElement descriptor = RequireSingleTrustedDescriptor(element);
        List<XElement> encryptedSecrets =
        [
            .. element.Descendants().Where(static descendant => string.Equals(descendant.Name.LocalName, EncryptedSecretLocalName, StringComparison.OrdinalIgnoreCase)),
        ];

        if (encryptedSecrets.Count == 0)
        {
            throw new CryptographicException(UntrustedKeyMessage);
        }

        foreach (XElement encryptedSecret in encryptedSecrets)
        {
            if (!encryptedSecret.Ancestors().Contains(descriptor) || !IsTrustedEncryptedSecret(encryptedSecret))
            {
                throw new CryptographicException(UntrustedKeyMessage);
            }
        }
    }

    private static XElement RequireSingleTrustedDescriptor(XElement keyElement)
    {
        List<XElement> descriptors =
        [
            .. keyElement.Elements().Where(static child => string.Equals(child.Name.LocalName, DescriptorLocalName, StringComparison.OrdinalIgnoreCase)),
        ];

        if (descriptors.Count != 1 || descriptors[0].Name != DescriptorElementName)
        {
            throw new CryptographicException(UntrustedKeyMessage);
        }

        string? deserializerType = descriptors[0].Attribute(DeserializerTypeAttributeName)?.Value;

        return MatchesAssemblyQualifiedType(deserializerType, TrustedDeserializerTypeName, TrustedDeserializerAssemblyName)
            ? descriptors[0]
            : throw new CryptographicException(UntrustedKeyMessage);
    }

    private static bool IsTrustedEncryptedSecret(XElement encryptedSecret)
    {
        if (encryptedSecret.Name != EncryptedSecretElementName)
        {
            return false;
        }

        string? decryptorTypeName = encryptedSecret.Attribute(DecryptorTypeAttributeName)?.Value;

        if (!MatchesAssemblyQualifiedType(decryptorTypeName, TrustedDecryptorTypeName, TrustedDecryptorAssemblyName))
        {
            return false;
        }

        List<XElement> children = [.. encryptedSecret.Elements()];

        return children.Count == 1 && children[0].Name == EncryptedKeyElementName;
    }

    private static bool MatchesAssemblyQualifiedType(string? assemblyQualifiedName, string expectedTypeName, string expectedAssemblyName)
    {
        if (string.IsNullOrWhiteSpace(assemblyQualifiedName))
        {
            return false;
        }

        string[] parts = assemblyQualifiedName.Split(',');

        return parts.Length >= 2
            && string.Equals(parts[0].Trim(), expectedTypeName, StringComparison.Ordinal)
            && string.Equals(parts[1].Trim(), expectedAssemblyName, StringComparison.Ordinal);
    }
}