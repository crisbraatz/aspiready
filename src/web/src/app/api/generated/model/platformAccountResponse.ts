/**
 * An account as the platform administrators see it in the list.
 */
export interface PlatformAccountResponse {
  /** The identifier of the account. */
  accountId: string;
  /** The account name. */
  name: string;
  /** The account e-mail address. */
  email: string;
  /** Either `active` or `blocked`. */
  status: string;
  /** When the account was created. */
  createdAt: string;
  /**
   * When the account was last used to access the platform. Null when it never was.
   * @nullable
   */
  lastAccessAt: string | null;
  /**
   * The version of the photo for `GET /api/accounts/{accountId}/photo?v=`. Null when the account has no photo.
   * @nullable
   */
  photoVersion: string | null;
}
