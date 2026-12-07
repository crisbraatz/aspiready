/**
 * The result of completing the recovery.
 */
export interface CompleteRecoveryResponse {
  /** The new recovery key in groups of four characters. It is shown once and only its hash is stored. */
  recoveryKey: string;
}
