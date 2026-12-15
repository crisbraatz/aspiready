/**
 * The new e-mail address and the grant that proves the person is present.
 */
export interface RequestEmailChangeRequest {
  /**
   * The grant of the `email.change` ceremony.
   * @nullable
   */
  grantId: string | null;
  /**
   * A valid e-mail address of at most 256 characters, different from the current one.
   * @nullable
   */
  email: string | null;
}
