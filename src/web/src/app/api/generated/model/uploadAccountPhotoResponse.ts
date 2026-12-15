/**
 * The stored profile photo.
 */
export interface UploadAccountPhotoResponse {
  /** The version for `GET /api/accounts/{accountId}/photo?v=`. It changes with every photo. */
  photoVersion: string;
}
