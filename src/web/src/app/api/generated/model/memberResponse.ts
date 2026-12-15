/**
 * A member of an organization as the list shows them.
 */
export interface MemberResponse {
  /** The identifier of the member account. */
  accountId: string;
  /** The name of the member. */
  name: string;
  /** The e-mail address of the member. */
  email: string;
  /** Whether the member is the signed-in account. */
  isSelf: boolean;
  /**
   * The version of the photo for `GET /api/accounts/{accountId}/photo?v=`. Null when the member has no photo.
   * @nullable
   */
  photoVersion: string | null;
}
