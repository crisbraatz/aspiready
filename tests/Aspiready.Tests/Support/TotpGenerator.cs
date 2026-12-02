using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;

namespace Aspiready.Tests.Support;

internal static class TotpGenerator
{
    public const int StepSeconds = 30;

    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    private const int Digits = 6;

    public static string Generate(string base32Key, DateTimeOffset at)
    {
        ArgumentException.ThrowIfNullOrEmpty(base32Key);

        return Generate(DecodeBase32(base32Key), at);
    }

    public static string Generate(byte[] key, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(key);

        long step = Math.DivRem(at.ToUnixTimeSeconds(), StepSeconds, out long _);
        byte[] counter = new byte[sizeof(long)];

        BinaryPrimitives.WriteInt64BigEndian(counter, step);

        byte[] hash = CryptographicOperations.HmacData(HashAlgorithmName.SHA1, key, counter);
        int offset = hash[^1] & 0x0F;
        int binary = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset)) & 0x7FFFFFFF;

        return (binary % 1_000_000).ToString(new string('0', Digits), CultureInfo.InvariantCulture);
    }

    public static byte[] DecodeBase32(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);

        List<byte> bytes = [];
        int buffer = 0;
        int bits = 0;

        foreach (char character in value.TrimEnd('='))
        {
            buffer = (buffer << 5) | Base32Alphabet.IndexOf(char.ToUpperInvariant(character), StringComparison.Ordinal);
            bits += 5;

            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)((buffer >> bits) & 0xFF));
            }
        }

        return [.. bytes];
    }
}