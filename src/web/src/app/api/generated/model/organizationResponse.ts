/**
 * An organization as its administrators see it in Settings.
 */
export interface OrganizationResponse {
  /** The identifier of the organization. */
  organizationId: string;
  /**
   * The organization name. It is null until the organization is configured.
   * @nullable
   */
  name: string | null;
  /** Either `needsConfiguration`, `active` or `suspended`. */
  status: string;
  /** Whether the organization database is ready, so the configuration can be completed. */
  ready: boolean;
  /**
   * The version of the logo for `GET /api/organizations/{id}/logo?v=`. Null when the organization has no logo.
   * @nullable
   */
  logoVersion: string | null;
  /**
   * The row version. Changes send it back in the `If-Match` header.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  version: number | string;
}
