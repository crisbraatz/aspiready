using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Profile.Photo.DeletePhotoObject;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Profile.Photo.RemoveAccountPhoto;

public static class RemoveAccountPhotoHandler
{
    public static async Task<(RemoveAccountPhotoOutcome, DeletePhotoObjectCommand?)> HandleAsync(
        RemoveAccountPhotoCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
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
            return (RemoveAccountPhotoOutcome.AccountNotFound, null);
        }

        if (command.ExpectedVersion != current.ProfileVersion)
        {
            return (RemoveAccountPhotoOutcome.VersionMismatch, null);
        }

        if (current.PhotoObjectId is not { } objectId)
        {
            return (RemoveAccountPhotoOutcome.Removed, null);
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        _ = await platform.Users
            .Where(account => account.Id == command.AccountId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.PhotoObjectId, (Guid?)null)
                    .SetProperty(account => account.PhotoContentType, (string?)null)
                    .SetProperty(account => account.ProfileVersion, account => account.ProfileVersion + 1),
                cancellationToken)
            .ConfigureAwait(false);

        _ = platform.AuditEntries.Add(AuditEntries.ByPlatform(AuditActions.AccountPhotoRemoved, command.AccountId, command.AccountId, clientAddressHash, now));

        return (RemoveAccountPhotoOutcome.Removed, new DeletePhotoObjectCommand(AccountPhoto.ObjectKey(command.AccountId, objectId)));
    }
}