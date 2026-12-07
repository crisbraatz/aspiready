/**
 * The sensitive operation the person wants to confirm.
 */
export interface BeginGrantRequest {
  /** The operation: `totp.enable`, `totp.disable` or `recoveryKey.regenerate`. */
  action: string;
  /**
   * The resource the grant is bound to, up to 128 characters. It defaults to the account id.
   * @nullable
   */
  resourceId: string | null;
}
