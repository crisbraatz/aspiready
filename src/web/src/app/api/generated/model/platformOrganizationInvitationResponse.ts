/**
 * A pending member invitation.
 */
export interface PlatformOrganizationInvitationResponse {
  /** The identifier of the invitation. */
  invitationId: string;
  /** The e-mail address the invitation was sent to. */
  email: string;
  /** The role the person receives: `administrator` or `member`. */
  role: string;
  /**
   * When the invitation e-mail was sent. Null until it is sent.
   * @nullable
   */
  sentAt: string | null;
  /** When the invitation expires. */
  expiresAt: string;
  /** Whether the invitation already expired and can no longer be accepted. */
  expired: boolean;
}
