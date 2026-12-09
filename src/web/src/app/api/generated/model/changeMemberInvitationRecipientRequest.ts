/**
 * The new recipient of a pending member invitation.
 */
export interface ChangeMemberInvitationRecipientRequest {
  /**
   * A single e-mail address of at most 256 characters, with no display name.
   * @nullable
   */
  email: string | null;
}
