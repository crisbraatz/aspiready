/**
 * The code sent to the new address.
 */
export interface ConfirmEmailChangeRequest {
  /**
   * The 6-digit code; spaces are ignored.
   * @nullable
   */
  code: string | null;
}
