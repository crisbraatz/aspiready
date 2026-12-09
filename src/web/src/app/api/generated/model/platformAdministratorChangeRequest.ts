/**
 * Confirms a change of platform administrator access.
 */
export interface PlatformAdministratorChangeRequest {
  /**
   * The grant of the `platformAdministrator.grant` or `platformAdministrator.revoke` ceremony for this account, completed by the caller.
   * @nullable
   */
  grantId: string | null;
}
