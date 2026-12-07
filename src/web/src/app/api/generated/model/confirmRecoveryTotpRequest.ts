/**
 * Confirms the new authenticator key with a code from the authenticator app.
 */
export interface ConfirmRecoveryTotpRequest {
  /**
   * Six digits from the authenticator app. Spaces are ignored.
   * @nullable
   */
  code: string | null;
}
