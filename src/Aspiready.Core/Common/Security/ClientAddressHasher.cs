using System.Security.Cryptography;
using System.Text;

namespace Aspiready.Core.Common.Security;

public sealed class ClientAddressHasher(InstallationSecretKey secretKey)
{
    private const string UnknownAddress = "unknown";

    public async Task<string> HashAsync(string? address, CancellationToken cancellationToken)
    {
        byte[] key = await secretKey.GetAsync(cancellationToken).ConfigureAwait(false);

        return Hash(key, address);
    }

    public async Task<string?> TryHashAsync(string? address, CancellationToken cancellationToken)
    {
        byte[]? key = await secretKey.TryGetAsync(cancellationToken).ConfigureAwait(false);

        return key is null ? null : Hash(key, address);
    }

    private static string Hash(byte[] key, string? address)
    {
        byte[] message = Encoding.UTF8.GetBytes(string.IsNullOrWhiteSpace(address) ? UnknownAddress : address);

        return Convert.ToBase64String(HMACSHA256.HashData(key, message));
    }
}