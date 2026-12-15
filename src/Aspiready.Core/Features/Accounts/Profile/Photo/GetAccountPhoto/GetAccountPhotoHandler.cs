using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Storage;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Profile.Photo.GetAccountPhoto;

public static class GetAccountPhotoHandler
{
    public static async Task<GetAccountPhotoResult> HandleAsync(GetAccountPhotoQuery query, PlatformDbContext platform, ObjectStorage storage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(storage);

        if (!await AccountPhotoAccess.CanViewAsync(platform, query.ViewerAccountId, query.AccountId, cancellationToken).ConfigureAwait(false))
        {
            return GetAccountPhotoResult.NotFound;
        }

        var photo = await platform.Users
            .AsNoTracking()
            .Where(account => account.Id == query.AccountId && account.Status != AccountStatus.Deleted)
            .Select(account => new { account.PhotoObjectId, account.PhotoContentType })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (photo?.PhotoObjectId is not { } objectId || photo.PhotoContentType is null || query.PhotoVersion != objectId)
        {
            return GetAccountPhotoResult.NotFound;
        }

        try
        {
            StoredObject? image = await storage.OpenReadAsync(AccountPhoto.ObjectKey(query.AccountId, objectId), cancellationToken).ConfigureAwait(false);

            return image is null ? GetAccountPhotoResult.NotFound : new GetAccountPhotoResult(GetAccountPhotoOutcome.Found, image, photo.PhotoContentType);
        }
        catch (ObjectStorageUnavailableException)
        {
            return GetAccountPhotoResult.StorageUnavailable;
        }
    }
}