/**
 * The sensitive operation the person wants to confirm.
 */
export interface BeginGrantRequest {
  /** The operation: `totp.enable`, `totp.disable`, `recoveryKey.regenerate`, `platformAdministrator.grant` or `platformAdministrator.revoke`. */
  action: string;
  /**
   * The resource the grant is bound to, up to 128 characters. It defaults to the account id, except for the platform administrator actions, where it is required and is the target account id as a GUID.
   * @nullable
   */
  resourceId: string | null;
}
