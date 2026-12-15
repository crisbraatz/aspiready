namespace Aspiready.Core.Features.Accounts.Profile.Photo.UploadAccountPhoto;

public enum UploadAccountPhotoOutcome
{
    Uploaded,
    AccountNotFound,
    VersionMismatch,
    TooLarge,
    Unsupported,
    StorageUnavailable,
}