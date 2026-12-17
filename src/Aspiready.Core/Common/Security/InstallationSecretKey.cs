using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Core.Common.Security;

public sealed class InstallationSecretKey(IServiceScopeFactory scopeFactory)
{
    private byte[]? _key;

    public async Task<byte[]> GetAsync(CancellationToken cancellationToken)
    {
        return await TryGetAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The installation secret has not been created yet.");
    }

    public async Task<byte[]?> TryGetAsync(CancellationToken cancellationToken)
    {
        return _key ?? await LoadAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<byte[]?> LoadAsync(CancellationToken cancellationToken)
    {
        AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            PlatformDbContext platform = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            string? encoded = await platform.InstallationSecrets
                .AsNoTracking()
                .Select(secret => secret.Key)
                .SingleOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            if (encoded is null)
            {
                return null;
            }

            _key = Convert.FromBase64String(encoded);

            return _key;
        }
    }
}