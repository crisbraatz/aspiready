/**
 * The recovery session that the accepted proof opened.
 */
export interface RecoverySessionResponse {
  /** Whether the account has TOTP enabled, so a new authenticator secret must be set up before completing. */
  totpRequired: boolean;
  /** When the recovery session expires. */
  expiresAt: string;
}
