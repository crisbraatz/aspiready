/**
 * The TOTP code of the grant ceremony.
 */
export interface VerifyGrantCodeRequest {
  /**
   * Six digits from the authenticator app. Spaces are ignored.
   * @nullable
   */
  code: string | null;
}
