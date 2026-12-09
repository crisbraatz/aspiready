/**
 * The invitation that is being accepted.
 */
export interface InvitationSummaryResponse {
  /** The e-mail address the invitation was sent to. It cannot be changed by the invitee. */
  email: string;
  /** When the invitation stops being valid. */
  expiresAt: string;
  /** Either `installer` (the first administrator of the installation), `organization` (the administrator of an organization) or `member` (a member or administrator invited by an administrator). */
  kind: string;
  /**
   * The name of the organization the invitation is for. Null for the installer invitation.
   * @nullable
   */
  organizationName: string | null;
  /** Whether the e-mail address already has an account, so the person signs in and joins instead of creating one. Always false for the installer invitation. */
  accountExists: boolean;
  /** The role the invitation grants in the organization: `administrator` or `member`. */
  organizationRole: string;
}
