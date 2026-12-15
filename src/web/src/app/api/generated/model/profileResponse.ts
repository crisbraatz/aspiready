/**
 * The profile of the signed-in account.
 */
export interface ProfileResponse {
  /** The identifier of the account, used in `GET /api/accounts/{accountId}/photo?v=`. */
  accountId: string;
  /** The display name of the account. */
  name: string;
  /** The e-mail address of the account. */
  email: string;
  /**
   * The version of the photo for `GET /api/accounts/{accountId}/photo?v=`. Null when the account has no photo.
   * @nullable
   */
  photoVersion: string | null;
  /** The language of pages and e-mails: `en`, `pt-BR` or `es`. */
  language: string;
  /** Either `System`, `Light` or `Dark`. */
  appearance: string;
  /**
   * The profile version, also sent in the `ETag` header. Changes send it back in the `If-Match` header.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  version: number | string;
}
