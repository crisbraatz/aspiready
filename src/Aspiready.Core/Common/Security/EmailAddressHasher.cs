using System.Security.Cryptography;
using System.Text;

namespace Aspiready.Core.Common.Security;

public sealed class EmailAddressHasher(InstallationSecretKey secretKey)
{
    private const string Purpose = "recovery-email:";

    public async Task<string> HashAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(normalizedEmail);

        byte[] key = await secretKey.GetAsync(cancellationToken).ConfigureAwait(false);

        return Convert.ToBase64String(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(Purpose + normalizedEmail)));
    }
}