/**
 * The result of accepting an invitation.
 */
export interface AcceptInvitationResponse {
  /** The recovery key in groups of four characters. It is shown once and only its hash is stored. */
  recoveryKey: string;
  /** The organization the new account administers. The client continues to its configuration. */
  organizationId: string;
}
