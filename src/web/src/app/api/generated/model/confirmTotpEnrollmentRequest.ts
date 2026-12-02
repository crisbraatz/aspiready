/**
 * Confirms the enrollment with a code from the authenticator app.
 */
export interface ConfirmTotpEnrollmentRequest {
  /**
   * The grant of the `totp.enable` ceremony.
   * @nullable
   */
  grantId: string | null;
  /**
   * Six digits from the authenticator app. Spaces are ignored.
   * @nullable
   */
  code: string | null;
}
