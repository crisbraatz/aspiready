/**
 * The state of the recovery the browser carries.
 */
export interface RecoveryStateResponse {
  /** Either `proof` (waiting for the code and the recovery key) or `session` (proof accepted). */
  stage: string;
  /** When the recovery expires. */
  expiresAt: string;
  /**
   * In the proof stage, when a new code can be requested. Otherwise null.
   * @nullable
   */
  resendAvailableAt: string | null;
  /**
   * In the proof stage, how many wrong proofs are still allowed. Otherwise null.
   * @nullable
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  attemptsRemaining: number | string | null;
  /**
   * In the session stage, whether the new passkey was registered. Otherwise null.
   * @nullable
   */
  passkeyRegistered: boolean | null;
  /**
   * In the session stage, whether a new authenticator secret is needed. Otherwise null.
   * @nullable
   */
  totpRequired: boolean | null;
  /**
   * In the session stage, whether the new authenticator secret was confirmed. Otherwise null.
   * @nullable
   */
  totpConfirmed: boolean | null;
}
