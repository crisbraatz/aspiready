using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Aspiready.Tests.Support;

internal sealed class SoftwareAuthenticator(bool userVerified = true, string origin = "https://localhost", string relyingPartyId = "localhost") : IDisposable
{
    private const byte UserPresentFlag = 0x01;

    private const byte UserVerifiedFlag = 0x04;

    private const byte AttestedCredentialDataFlag = 0x40;

    private const int CoordinateLength = 32;

    private const int ES256 = -7;

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public byte[] CredentialId { get; } = RandomNumberGenerator.GetBytes(32);

    public byte[] CosePublicKey => BuildCoseKey();

    public string Create(string optionsJson, string? challengeOverride = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(optionsJson);

        using JsonDocument options = JsonDocument.Parse(optionsJson);
        string challenge = challengeOverride ?? options.RootElement.GetProperty("challenge").GetString()!;
        byte[] authenticatorData = BuildAuthenticatorData();
        string clientData = JsonSerializer.Serialize(new { type = "webauthn.create", challenge, origin, crossOrigin = false });

        object credential = new
        {
            id = Base64Url.EncodeToString(CredentialId),
            rawId = Base64Url.EncodeToString(CredentialId),
            type = "public-key",
            authenticatorAttachment = "platform",
            clientExtensionResults = new { },
            response = new
            {
                clientDataJSON = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(clientData)),
                attestationObject = Base64Url.EncodeToString(BuildAttestationObject(authenticatorData)),
                authenticatorData = Base64Url.EncodeToString(authenticatorData),
                publicKey = Base64Url.EncodeToString(_key.ExportSubjectPublicKeyInfo()),
                publicKeyAlgorithm = ES256,
                transports = new[] { "internal" },
            },
        };

        return JsonSerializer.Serialize(credential);
    }

    public string Get(string optionsJson, string userHandle, uint signCount = 1, bool? userVerifiedOverride = null, string? challengeOverride = null, string? originOverride = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(optionsJson);
        ArgumentException.ThrowIfNullOrEmpty(userHandle);

        using JsonDocument options = JsonDocument.Parse(optionsJson);
        string challenge = challengeOverride ?? options.RootElement.GetProperty("challenge").GetString()!;
        byte[] authenticatorData = BuildAssertionData(signCount, userVerifiedOverride ?? userVerified);
        byte[] clientData = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { type = "webauthn.get", challenge, origin = originOverride ?? origin, crossOrigin = false }));
        byte[] signedData = [.. authenticatorData, .. SHA256.HashData(clientData)];
        byte[] signature = _key.SignData(signedData, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);

        object credential = new
        {
            id = Base64Url.EncodeToString(CredentialId),
            rawId = Base64Url.EncodeToString(CredentialId),
            type = "public-key",
            authenticatorAttachment = "platform",
            clientExtensionResults = new { },
            response = new
            {
                clientDataJSON = Base64Url.EncodeToString(clientData),
                authenticatorData = Base64Url.EncodeToString(authenticatorData),
                signature = Base64Url.EncodeToString(signature),
                userHandle = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(userHandle)),
            },
        };

        return JsonSerializer.Serialize(credential);
    }

    public void Dispose()
    {
        _key.Dispose();
    }

    private byte[] BuildAssertionData(uint signCount, bool isUserVerified)
    {
        byte flags = (byte)(UserPresentFlag | (isUserVerified ? UserVerifiedFlag : 0));
        byte[] counter = new byte[4];

        BinaryPrimitives.WriteUInt32BigEndian(counter, signCount);

        return [.. SHA256.HashData(Encoding.UTF8.GetBytes(relyingPartyId)), flags, .. counter];
    }

    private static byte[] BuildAttestationObject(byte[] authenticatorData)
    {
        using MemoryStream stream = new();

        stream.WriteByte(0xA3);
        WriteText(stream, "fmt");
        WriteText(stream, "none");
        WriteText(stream, "attStmt");
        stream.WriteByte(0xA0);
        WriteText(stream, "authData");
        WriteBytes(stream, authenticatorData);

        return stream.ToArray();
    }

    private static void WriteText(MemoryStream stream, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);

        stream.WriteByte((byte)(0x60 | bytes.Length));
        stream.Write(bytes);
    }

    private static void WriteBytes(MemoryStream stream, byte[] bytes)
    {
        stream.WriteByte(0x58);
        stream.WriteByte((byte)bytes.Length);
        stream.Write(bytes);
    }

    private byte[] BuildAuthenticatorData()
    {
        using MemoryStream stream = new();
        byte flags = (byte)(UserPresentFlag | AttestedCredentialDataFlag | (userVerified ? UserVerifiedFlag : 0));
        byte[] credentialIdLength = new byte[2];

        BinaryPrimitives.WriteUInt16BigEndian(credentialIdLength, (ushort)CredentialId.Length);

        stream.Write(SHA256.HashData(Encoding.UTF8.GetBytes(relyingPartyId)));
        stream.WriteByte(flags);
        stream.Write(new byte[4]);
        stream.Write(new byte[16]);
        stream.Write(credentialIdLength);
        stream.Write(CredentialId);
        stream.Write(BuildCoseKey());

        return stream.ToArray();
    }

    private byte[] BuildCoseKey()
    {
        ECParameters parameters = _key.ExportParameters(includePrivateParameters: false);
        using MemoryStream stream = new();

        stream.Write([0xA5, 0x01, 0x02, 0x03, 0x26, 0x20, 0x01, 0x21, 0x58, CoordinateLength]);
        stream.Write(parameters.Q.X);
        stream.Write([0x22, 0x58, CoordinateLength]);
        stream.Write(parameters.Q.Y);

        return stream.ToArray();
    }
}