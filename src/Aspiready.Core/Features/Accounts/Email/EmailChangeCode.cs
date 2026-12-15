using System.Globalization;
using System.Security.Cryptography;

using Aspiready.Core.Common.Security;

namespace Aspiready.Core.Features.Accounts.Email;

public static class EmailChangeCode
{
    public const int Length = 6;

    private const int Exclusive = 1_000_000;

    public static string Generate()
    {
        return RandomNumberGenerator.GetInt32(Exclusive).ToString($"D{Length}", CultureInfo.InvariantCulture);
    }

    public static string? Normalize(string? code)
    {
        string? compact = code is null ? null : string.Concat(code.Where(character => !char.IsWhiteSpace(character)));

        return compact is { Length: Length } && compact.All(char.IsAsciiDigit) ? compact : null;
    }

    public static string Hash(Guid changeId, string code)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);

        return TokenHasher.Hash(string.Create(CultureInfo.InvariantCulture, $"{changeId:N}:{code}"));
    }
}