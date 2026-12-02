/**
 * Starts the enrollment of the authenticator app.
 */
export interface StartTotpEnrollmentRequest {
  /**
   * The grant of the `totp.enable` ceremony.
   * @nullable
   */
  grantId: string | null;
}
