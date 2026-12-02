/**
 * The state of the partial sign-in that waits for a TOTP code.
 */
export interface SignInChallengeResponse {
  /**
   * How many wrong codes are still allowed before the sign-in is discarded.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  attemptsRemaining: number | string;
  /** When the partial sign-in expires. */
  expiresAt: string;
}
