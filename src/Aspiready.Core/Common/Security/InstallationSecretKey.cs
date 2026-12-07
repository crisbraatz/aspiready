using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Core.Common.Security;

public sealed class InstallationSecretKey(IServiceScopeFactory scopeFactory)
{
    private byte[]? _key;

    public async Task<byte[]> GetAsync(CancellationToken cancellationToken)
    {
        return _key ?? await LoadAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<byte[]> LoadAsync(CancellationToken cancellationToken)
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