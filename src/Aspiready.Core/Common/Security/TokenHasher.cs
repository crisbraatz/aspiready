using System.Security.Cryptography;
using System.Text;

namespace Aspiready.Core.Common.Security;

public static class TokenHasher
{
    public static string Hash(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);

        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(value));

        return Convert.ToBase64String(digest);
    }

    public static bool AreEqual(string? left, string? right)
    {
        return left is not null && right is not null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(left), Encoding.UTF8.GetBytes(right));
    }
}