using System.Buffers.Text;
using System.Security.Cryptography;

using Aspiready.Core.Common.Security;

namespace Aspiready.Core.Features.Accounts.Sessions;

public static class SessionToken
{
    public const int ByteLength = 32;

    public static string Generate()
    {
        return Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(ByteLength));
    }

    public static string Hash(string token)
    {
        return TokenHasher.Hash(token);
    }
}