using System.Security.Cryptography;
using System.Text;

using Aspiready.Core.Common.Security;

namespace Aspiready.Core.Features.Accounts.RecoveryKey;

public static class RecoveryKeyGenerator
{
    public const int EntropyBytes = 20;

    public const int GroupLength = 4;

    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    private const int BitsPerCharacter = 5;

    private const int NormalizedLength = EntropyBytes * 8 / BitsPerCharacter;

    private const char GroupSeparator = '-';

    public static GeneratedRecoveryKey Generate()
    {
        byte[] entropy = RandomNumberGenerator.GetBytes(EntropyBytes);
        string normalized = Encode(entropy);

        return new GeneratedRecoveryKey(Format(normalized), TokenHasher.Hash(normalized));
    }

    public static string? Normalize(string? value)
    {
        if (value is null)
        {
            return null;
        }

        string compact = string.Concat(value.Where(character => character != GroupSeparator && !char.IsWhiteSpace(character)));

        if (compact.Length != NormalizedLength || !compact.All(char.IsAsciiLetterOrDigit))
        {
            return null;
        }

        string normalized = compact.ToUpperInvariant();

        return normalized.All(Alphabet.Contains) ? normalized : null;
    }

    private static string Encode(ReadOnlySpan<byte> bytes)
    {
        StringBuilder builder = new(bytes.Length * 8 / BitsPerCharacter);
        int buffer = 0;
        int bitsInBuffer = 0;

        foreach (byte value in bytes)
        {
            buffer = (buffer << 8) | value;
            bitsInBuffer += 8;

            while (bitsInBuffer >= BitsPerCharacter)
            {
                bitsInBuffer -= BitsPerCharacter;
                _ = builder.Append(Alphabet[(buffer >> bitsInBuffer) & 0x1F]);
            }
        }

        return builder.ToString();
    }

    private static string Format(string normalized)
    {
        return string.Join(GroupSeparator, normalized.Chunk(GroupLength).Select(group => new string(group)));
    }
}