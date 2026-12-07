/**
 * The e-mail address of the account to recover.
 */
export interface StartRecoveryRequest {
  /**
   * A valid e-mail address of at most 256 characters.
   * @nullable
   */
  email: string | null;
}
