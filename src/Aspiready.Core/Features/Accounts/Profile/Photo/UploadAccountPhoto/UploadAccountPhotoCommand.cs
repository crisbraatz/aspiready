namespace Aspiready.Core.Features.Accounts.Profile.Photo.UploadAccountPhoto;

public sealed record UploadAccountPhotoCommand(Guid AccountId, int? ExpectedVersion, ReadOnlyMemory<byte> Content, string? ClientAddress);