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
}
