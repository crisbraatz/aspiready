using Aspiready.Core.Infrastructure.Storage;

namespace Aspiready.Core.Features.Organizations.Logo.DeleteLogoObject;

public static class DeleteLogoObjectHandler
{
    public static async Task HandleAsync(DeleteLogoObjectCommand command, ObjectStorage storage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(storage);

        await storage.DeleteAsync(command.ObjectKey, cancellationToken).ConfigureAwait(false);
    }
}