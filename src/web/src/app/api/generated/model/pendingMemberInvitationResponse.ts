/**
 * A pending member invitation.
 */
export interface PendingMemberInvitationResponse {
  /** The identifier of the invitation. */
  invitationId: string;
  /** The e-mail address the invitation was sent to. */
  email: string;
  /** The role the person receives, either `administrator` or `member`. */
  role: string;
  /**
   * When the e-mail was sent. Null while the e-mail is still being sent.
   * @nullable
   */
  sentAt: string | null;
  /** When the link stops working. */
  expiresAt: string;
  /** Whether the link already expired unused. The invitation can still be resent, changed or cancelled. */
  expired: boolean;
}
