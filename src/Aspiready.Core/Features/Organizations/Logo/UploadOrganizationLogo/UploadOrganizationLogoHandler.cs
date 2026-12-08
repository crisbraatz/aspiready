using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations.Logo.DeleteLogoObject;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Storage;

namespace Aspiready.Core.Features.Organizations.Logo.UploadOrganizationLogo;

public static class UploadOrganizationLogoHandler
{
    public static async Task<(UploadOrganizationLogoResult, DeleteLogoObjectCommand?)> HandleAsync(
        UploadOrganizationLogoCommand command,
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

        (OrganizationAdministration administration, Organization? organization) = await OrganizationAccess.LoadForAdministrationAsync(platform, command.AccountId, command.OrganizationId, cancellationToken).ConfigureAwait(false);

        if (administration == OrganizationAdministration.Forbidden)
        {
            return (UploadOrganizationLogoResult.Of(UploadOrganizationLogoOutcome.Forbidden), null);
        }

        if (organization is null)
        {
            return (UploadOrganizationLogoResult.Of(UploadOrganizationLogoOutcome.NotFound), null);
        }

        if (command.ExpectedVersion != organization.Version)
        {
            return (UploadOrganizationLogoResult.Of(UploadOrganizationLogoOutcome.VersionMismatch), null);
        }

        byte[] content = await ReadAsync(command.Content, cancellationToken).ConfigureAwait(false);

        if (content.Length > LogoFormat.MaxBytes)
        {
            return (UploadOrganizationLogoResult.Of(UploadOrganizationLogoOutcome.TooLarge), null);
        }

        string? contentType = LogoFormat.Detect(content);

        if (contentType is null)
        {
            return (UploadOrganizationLogoResult.Of(UploadOrganizationLogoOutcome.Unsupported), null);
        }

        Guid objectId = Guid.CreateVersion7();

        try
        {
            using MemoryStream stream = new(content, writable: false);
            await storage.PutAsync(OrganizationLogo.ObjectKey(organization.Id, objectId), stream, contentType, cancellationToken).ConfigureAwait(false);
        }
        catch (ObjectStorageUnavailableException)
        {
            return (UploadOrganizationLogoResult.Of(UploadOrganizationLogoOutcome.StorageUnavailable), null);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);
        DeleteLogoObjectCommand? cleanup = organization.LogoObjectId is { } previous ? new DeleteLogoObjectCommand(OrganizationLogo.ObjectKey(organization.Id, previous)) : null;

        organization.LogoObjectId = objectId;
        organization.LogoContentType = contentType;

        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.OrganizationLogoChanged, organization.Id, organization.Id, command.AccountId, clientAddressHash, now));

        return (new UploadOrganizationLogoResult(UploadOrganizationLogoOutcome.Uploaded, objectId), cleanup);
    }

    private static async Task<byte[]> ReadAsync(Stream source, CancellationToken cancellationToken)
    {
        using MemoryStream buffer = new();
        byte[] chunk = new byte[16 * 1024];

        while (buffer.Length <= LogoFormat.MaxBytes)
        {
            int read = await source.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);

            if (read == 0)
            {
                break;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        return buffer.ToArray();
    }
}