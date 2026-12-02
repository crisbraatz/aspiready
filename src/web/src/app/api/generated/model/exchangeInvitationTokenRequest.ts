/**
 * The invitation token taken from the link fragment.
 */
export interface ExchangeInvitationTokenRequest {
  /** The token exactly as it appears after `#token=` in the invitation link. */
  token: string;
}
