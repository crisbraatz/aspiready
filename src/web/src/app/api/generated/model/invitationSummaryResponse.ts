/**
 * The invitation that is being accepted.
 */
export interface InvitationSummaryResponse {
  /** The e-mail address the invitation was sent to. It cannot be changed by the invitee. */
  email: string;
  /** When the invitation stops being valid. */
  expiresAt: string;
}
