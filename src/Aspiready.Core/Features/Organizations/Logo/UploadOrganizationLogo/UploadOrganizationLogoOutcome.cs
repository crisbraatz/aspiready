namespace Aspiready.Core.Features.Organizations.Logo.UploadOrganizationLogo;

public enum UploadOrganizationLogoOutcome
{
    Uploaded,
    NotFound,
    Forbidden,
    VersionMismatch,
    TooLarge,
    Unsupported,
    StorageUnavailable,
}