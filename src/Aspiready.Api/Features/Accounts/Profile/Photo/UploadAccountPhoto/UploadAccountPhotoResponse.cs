namespace Aspiready.Api.Features.Accounts.Profile.Photo.UploadAccountPhoto;

/// <summary>
/// The stored profile photo.
/// </summary>
/// <param name="PhotoVersion">The version for <c>GET /api/accounts/{accountId}/photo?v=</c>. It changes with every photo.</param>
internal sealed record UploadAccountPhotoResponse(Guid PhotoVersion);