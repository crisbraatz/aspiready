/**
 * The timing of an e-mail change request.
 */
export interface EmailChangeRequestResponse {
  /** When a new code can be requested. */
  resendAvailableAt: string;
  /** When the request expires if the code is not used. */
  expiresAt: string;
}
