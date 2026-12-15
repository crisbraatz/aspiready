/**
 * An account as the platform administrators see it in the detail.
 */
export interface PlatformAccountDetailResponse {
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
  /** Whether the account is a platform administrator. */
  isPlatformAdministrator: boolean;
  /**
   * The number of device sessions still inside the idle and absolute limits.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  activeSessionCount: number | string;
  /** Whether the account is the caller's own. Actions on one's own account are refused. */
  isSelf: boolean;
  /**
   * The version to send in the `If-Match` header of block, unblock, make and remove platform administrator.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  version: number | string;
  /**
   * The version of the photo for `GET /api/accounts/{accountId}/photo?v=`. Null when the account has no photo.
   * @nullable
   */
  photoVersion: string | null;
}
