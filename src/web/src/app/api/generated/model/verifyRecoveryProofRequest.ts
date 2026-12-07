/**
 * The two proofs of ownership: the code from the e-mail and the recovery key of the account.
 */
export interface VerifyRecoveryProofRequest {
  /**
   * The six digits from the e-mail. Spaces are ignored.
   * @nullable
   */
  code: string | null;
  /**
   * The recovery key of the account. Case, hyphens and spaces are ignored.
   * @nullable
   */
  recoveryKey: string | null;
}
