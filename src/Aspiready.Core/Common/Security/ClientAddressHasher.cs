using System.Security.Cryptography;
using System.Text;

using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Core.Common.Security;

public sealed class ClientAddressHasher(IServiceScopeFactory scopeFactory)
{
    private const string UnknownAddress = "unknown";

    private byte[]? _key;

    public async Task<string> HashAsync(string? address, CancellationToken cancellationToken)
    {
        byte[] key = _key ?? await LoadKeyAsync(cancellationToken).ConfigureAwait(false);
        byte[] message = Encoding.UTF8.GetBytes(string.IsNullOrWhiteSpace(address) ? UnknownAddress : address);

        return Convert.ToBase64String(HMACSHA256.HashData(key, message));
    }

    private async Task<byte[]> LoadKeyAsync(CancellationToken cancellationToken)
    {
        AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            PlatformDbContext platform = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            string encoded = await platform.InstallationSecrets
                .AsNoTracking()
                .Select(secret => secret.Key)
                .SingleAsync(cancellationToken)
                .ConfigureAwait(false);

            _key = Convert.FromBase64String(encoded);

            return _key;
        }
    }
}