/**
 * The next step of a grant after the passkey was verified.
 */
export interface GrantStepResponse {
  /** `true` when a TOTP code must still be sent to the code endpoint; `false` when the grant is ready to use. */
  totpRequired: boolean;
}
