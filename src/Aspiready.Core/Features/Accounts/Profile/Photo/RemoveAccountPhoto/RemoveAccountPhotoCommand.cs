namespace Aspiready.Core.Features.Accounts.Profile.Photo.RemoveAccountPhoto;

public sealed record RemoveAccountPhotoCommand(Guid AccountId, int? ExpectedVersion, string? ClientAddress);