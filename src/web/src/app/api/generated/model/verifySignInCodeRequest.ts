/**
 * The TOTP code the person typed.
 */
export interface VerifySignInCodeRequest {
  /**
   * Six digits from the authenticator app. Spaces are ignored.
   * @nullable
   */
  code: string | null;
}
