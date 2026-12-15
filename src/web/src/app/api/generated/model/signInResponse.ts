/**
 * The next step after a successful passkey assertion.
 */
export interface SignInResponse {
  /** `true` when no session exists yet and a 6-digit code must be sent to the challenge endpoint; `false` when the session cookie is set. */
  totpRequired: boolean;
  /**
   * The language of the account (the configured language in single-language installations): `en`, `pt-BR` or `es`. Null while a code is still required.
   * @nullable
   */
  language: string | null;
  /**
   * Either `System`, `Light` or `Dark`. Null while a code is still required.
   * @nullable
   */
  appearance: string | null;
}
