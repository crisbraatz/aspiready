/**
 * The name and the passkey of the new account.
 */
export interface AcceptInstallerInvitationRequest {
  /** The display name of the new account. It is trimmed and must have 1 to 100 characters. */
  name: string;
  /** The result of `navigator.credentials.create` converted with `toJSON()` and serialized as a JSON string. */
  credential: string;
  /**
   * The locale of the page the invitee is using (`en`, `pt-BR` or `es`). It becomes the language of the account. Other values are ignored.
   * @nullable
   */
  language?: string | null;
}
