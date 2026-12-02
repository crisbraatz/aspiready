/**
 * The next step after a successful passkey assertion.
 */
export interface SignInResponse {
  /** `true` when no session exists yet and a 6-digit code must be sent to the challenge endpoint; `false` when the session cookie is set. */
  totpRequired: boolean;
}
