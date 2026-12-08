/**
 * An organization the signed-in account administers.
 */
export interface MyOrganizationResponse {
  /** The identifier of the organization. */
  organizationId: string;
  /**
   * The organization name. It is null until the organization is configured.
   * @nullable
   */
  name: string | null;
  /** Either `needsConfiguration`, `active` or `suspended`. */
  status: string;
  /**
   * The version of the logo for `GET /api/organizations/{id}/logo?v=`. Null when the organization has no logo.
   * @nullable
   */
  logoVersion: string | null;
  /** Whether the organization still has to be configured. */
  needsConfiguration: boolean;
  /** Whether the organization database is ready, so the configuration can be completed. */
  ready: boolean;
}
