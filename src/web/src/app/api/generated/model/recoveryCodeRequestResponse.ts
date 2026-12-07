/**
 * The timing of a recovery code request.
 */
export interface RecoveryCodeRequestResponse {
  /** When a new code can be requested. */
  resendAvailableAt: string;
  /** When the recovery expires if the code is not used. */
  expiresAt: string;
}
