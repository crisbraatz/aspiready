/**
 * The security summary of the signed-in account.
 */
export interface AccountSecurityResponse {
  /** The display name of the account. */
  name: string;
  /** The e-mail address of the account. */
  email: string;
  /** Whether sign-in and sensitive operations ask for a TOTP code. */
  totpEnabled: boolean;
  /**
   * When the current recovery key was created. It is null for an account without a recovery key.
   * @nullable
   */
  recoveryKeyCreatedAt: string | null;
  /** Whether the person confirmed that the current recovery key was saved. A new or replaced key starts as not acknowledged. */
  recoveryKeyAcknowledged: boolean;
  /** Whether the account administers the installation, so the client shows the platform links. */
  isPlatformAdministrator: boolean;
}
