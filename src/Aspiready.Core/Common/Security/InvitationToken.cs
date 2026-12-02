using System.Buffers.Text;
using System.Security.Cryptography;

namespace Aspiready.Core.Common.Security;

public static class InvitationToken
{
    public const int ByteLength = 32;

    public static string Generate()
    {
        return Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(ByteLength));
    }
}