/**
 * The person to invite.
 */
export interface ChangeOrganizationInvitationRecipientRequest {
  /**
   * A single e-mail address of at most 256 characters, with no display name.
   * @nullable
   */
  email: string | null;
  /**
   * The language of the invitation e-mail: `en`, `pt-BR` or `es`. Ignored in single-language installations.
   * @nullable
   */
  language: string | null;
}
