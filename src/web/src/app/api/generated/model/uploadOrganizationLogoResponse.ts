/**
 * The stored logo.
 */
export interface UploadOrganizationLogoResponse {
  /** The version for `GET /api/organizations/{id}/logo?v=`. It changes with every logo. */
  logoVersion: string;
}
