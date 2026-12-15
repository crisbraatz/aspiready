namespace Aspiready.Core.Features.Accounts.Profile.Photo.UploadAccountPhoto;

public sealed record UploadAccountPhotoResult(UploadAccountPhotoOutcome Outcome, Guid? PhotoVersion)
{
    public static UploadAccountPhotoResult Of(UploadAccountPhotoOutcome outcome)
    {
        return new UploadAccountPhotoResult(outcome, PhotoVersion: null);
    }
}