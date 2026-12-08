/**
 * An organization as the platform administrators see it.
 */
export interface PlatformOrganizationResponse {
  /** The identifier of the organization. */
  organizationId: string;
  /**
   * The organization name. It is null until the name is set.
   * @nullable
   */
  name: string | null;
  /** Either `preparing` (the database is not ready), `needsConfiguration`, `active` or `suspended`. */
  status: string;
  /**
   * The e-mail address the pending invitation was sent to. Null when no invitation is pending.
   * @nullable
   */
  responsibleEmail: string | null;
  /** Whether the invitation can be resent, changed or cancelled: the organization needs configuration and its invitation was not accepted. */
  invitationManageable: boolean;
  /** The name of the organization database. */
  databaseName: string;
  /**
   * The version of the logo for `GET /api/organizations/{id}/logo?v=`. Null when the organization has no logo.
   * @nullable
   */
  logoVersion: string | null;
  /** When the organization was created. */
  createdAt: string;
}
