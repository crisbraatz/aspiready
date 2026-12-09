/**
 * An organization an account belongs to.
 */
export interface PlatformAccountOrganizationResponse {
  /** The identifier of the organization. */
  organizationId: string;
  /**
   * The organization name. It is null until the name is set.
   * @nullable
   */
  name: string | null;
  /**
   * The version of the logo for `GET /api/organizations/{id}/logo?v=`. Null when the organization has no logo.
   * @nullable
   */
  logoVersion: string | null;
  /** Either `administrator` or `member`. */
  role: string;
  /** Either `active` or `blocked`. Removed memberships are not listed. */
  membershipStatus: string;
  /** Either `preparing`, `needsConfiguration`, `active` or `suspended`. */
  organizationStatus: string;
}
