using System.Security.Cryptography;
using System.Text;

namespace Aspiready.Core.Common.Security;

public sealed class ClientAddressHasher(InstallationSecretKey secretKey)
{
    private const string UnknownAddress = "unknown";

    public async Task<string> HashAsync(string? address, CancellationToken cancellationToken)
    {
        byte[] key = await secretKey.GetAsync(cancellationToken).ConfigureAwait(false);
        byte[] message = Encoding.UTF8.GetBytes(string.IsNullOrWhiteSpace(address) ? UnknownAddress : address);

        return Convert.ToBase64String(HMACSHA256.HashData(key, message));
    }
}