/**
 * Something that stops the signed-in account from being deleted until it is solved.
 */
export interface DeletionBlockerResponse {
  /** Either `platformAdministrator` (the account is the only active platform administrator) or `organizationAdministrator` (the account is the only active administrator of an organization). */
  kind: string;
  /**
   * The organization, for `organizationAdministrator`. Otherwise null.
   * @nullable
   */
  organizationId: string | null;
  /**
   * The organization name, for `organizationAdministrator`. Null otherwise and until the organization is configured.
   * @nullable
   */
  organizationName: string | null;
  /**
   * Either `needsConfiguration`, `active` or `suspended`, for `organizationAdministrator`. Otherwise null.
   * @nullable
   */
  organizationStatus: string | null;
}
