using Aspiready.Core.Common.Images;
using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Profile.Photo.DeletePhotoObject;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Storage;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Profile.Photo.UploadAccountPhoto;

public static class UploadAccountPhotoHandler
{
    public static async Task<(UploadAccountPhotoResult, DeletePhotoObjectCommand?)> HandleAsync(
        UploadAccountPhotoCommand command,
        PlatformDbContext platform,
        ObjectStorage storage,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        await AccountRowLock.AcquireAsync(platform, command.AccountId, cancellationToken).ConfigureAwait(false);

        var current = await platform.Users
            .AsNoTracking()
            .Where(account => account.Id == command.AccountId && account.Status == AccountStatus.Active)
            .Select(account => new { account.ProfileVersion, account.PhotoObjectId })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (current is null)
        {
            return (UploadAccountPhotoResult.Of(UploadAccountPhotoOutcome.AccountNotFound), null);
        }

        if (command.ExpectedVersion != current.ProfileVersion)
        {
            return (UploadAccountPhotoResult.Of(UploadAccountPhotoOutcome.VersionMismatch), null);
        }

        if (command.Content.Length > ImageFormat.MaxBytes)
        {
            return (UploadAccountPhotoResult.Of(UploadAccountPhotoOutcome.TooLarge), null);
        }

        string? contentType = ImageFormat.Detect(command.Content.Span);

        if (contentType is null)
        {
            return (UploadAccountPhotoResult.Of(UploadAccountPhotoOutcome.Unsupported), null);
        }

        Guid objectId = Guid.CreateVersion7();

        if (!await TryStoreAsync(storage, AccountPhoto.ObjectKey(command.AccountId, objectId), command.Content, contentType, cancellationToken).ConfigureAwait(false))
        {
            return (UploadAccountPhotoResult.Of(UploadAccountPhotoOutcome.StorageUnavailable), null);
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);
        DeletePhotoObjectCommand? cleanup = current.PhotoObjectId is { } previous ? new DeletePhotoObjectCommand(AccountPhoto.ObjectKey(command.AccountId, previous)) : null;

        await ApplyAsync(platform, command.AccountId, objectId, contentType, clientAddressHash, now, cancellationToken).ConfigureAwait(false);

        return (new UploadAccountPhotoResult(UploadAccountPhotoOutcome.Uploaded, objectId), cleanup);
    }

    private static async Task ApplyAsync(PlatformDbContext platform, Guid accountId, Guid objectId, string contentType, string clientAddressHash, DateTimeOffset now, CancellationToken cancellationToken)
    {
        _ = await platform.Users
            .Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.PhotoObjectId, objectId)
                    .SetProperty(account => account.PhotoContentType, contentType)
                    .SetProperty(account => account.ProfileVersion, account => account.ProfileVersion + 1),
                cancellationToken)
            .ConfigureAwait(false);

        _ = platform.AuditEntries.Add(AuditEntries.ByPlatform(AuditActions.AccountPhotoChanged, accountId, accountId, clientAddressHash, now));
    }

    private static async Task<bool> TryStoreAsync(ObjectStorage storage, string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken)
    {
        try
        {
            using MemoryStream stream = new(content.ToArray(), writable: false);
            await storage.PutAsync(key, stream, contentType, cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (ObjectStorageUnavailableException)
        {
            return false;
        }
    }
}