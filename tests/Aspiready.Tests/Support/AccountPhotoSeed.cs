using Aspiready.Core.Common.Images;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Support;

internal static class AccountPhotoSeed
{
    public static async Task<Guid> SetAsync(IntegrationFixture fixture, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        Guid objectId = Guid.CreateVersion7();

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Users
                .Where(account => account.Id == accountId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(account => account.PhotoObjectId, objectId)
                        .SetProperty(account => account.PhotoContentType, ImageFormat.Png),
                    TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }

        return objectId;
    }
}