/**
 * The proof that the person is present and wants this account deleted.
 */
export interface DeleteAccountRequest {
  /**
   * The grant of the `account.delete` ceremony.
   * @nullable
   */
  grantId: string | null;
  /**
   * The e-mail address of the account, typed by the person. The match ignores letter case.
   * @nullable
   */
  email: string | null;
}
