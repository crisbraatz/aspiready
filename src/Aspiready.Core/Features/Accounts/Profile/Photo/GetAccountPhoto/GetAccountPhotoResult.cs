using Aspiready.Core.Infrastructure.Storage;

namespace Aspiready.Core.Features.Accounts.Profile.Photo.GetAccountPhoto;

public sealed record GetAccountPhotoResult(GetAccountPhotoOutcome Outcome, StoredObject? Image, string? ContentType)
{
    public static GetAccountPhotoResult NotFound { get; } = new(GetAccountPhotoOutcome.NotFound, Image: null, ContentType: null);

    public static GetAccountPhotoResult StorageUnavailable { get; } = new(GetAccountPhotoOutcome.StorageUnavailable, Image: null, ContentType: null);
}