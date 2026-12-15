namespace Aspiready.Core.Features.Accounts.Profile.Photo.GetAccountPhoto;

public sealed record GetAccountPhotoQuery(Guid ViewerAccountId, Guid AccountId, Guid? PhotoVersion);