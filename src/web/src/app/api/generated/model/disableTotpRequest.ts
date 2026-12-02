/**
 * Turns TOTP off.
 */
export interface DisableTotpRequest {
  /**
   * The grant of the `totp.disable` ceremony.
   * @nullable
   */
  grantId: string | null;
}
