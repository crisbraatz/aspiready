/**
 * Confirms the replacement of the recovery key.
 */
export interface RegenerateRecoveryKeyRequest {
  /**
   * The grant of the `recoveryKey.regenerate` ceremony.
   * @nullable
   */
  grantId: string | null;
}
