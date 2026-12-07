/**
 * The new recovery key.
 */
export interface RegenerateRecoveryKeyResponse {
  /** The recovery key in groups of four characters. It is shown once and only its hash is stored. */
  recoveryKey: string;
}
