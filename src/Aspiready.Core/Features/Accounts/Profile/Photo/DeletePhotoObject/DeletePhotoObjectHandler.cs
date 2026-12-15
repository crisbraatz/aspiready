using Aspiready.Core.Infrastructure.Storage;

namespace Aspiready.Core.Features.Accounts.Profile.Photo.DeletePhotoObject;

public static class DeletePhotoObjectHandler
{
    public static async Task HandleAsync(DeletePhotoObjectCommand command, ObjectStorage storage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(storage);

        await storage.DeleteAsync(command.ObjectKey, cancellationToken).ConfigureAwait(false);
    }
}