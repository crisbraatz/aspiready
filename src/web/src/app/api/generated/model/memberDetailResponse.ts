/**
 * The detail of a member of an organization.
 */
export interface MemberDetailResponse {
  /** The identifier of the member account. */
  accountId: string;
  /** The name of the member. */
  name: string;
  /** The e-mail address of the member. */
  email: string;
  /** The role of the member, either `administrator` or `member`. */
  role: string;
  /** The status of the membership, either `active` or `blocked`. */
  status: string;
  /** When the member last joined the organization. */
  joinedAt: string;
  /** Whether the member is the signed-in account. */
  isSelf: boolean;
  /**
   * The row version of the membership; send it in the `If-Match` header of the management routes.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  version: number | string;
  /** The role of the signed-in account in the organization, either `administrator` or `member`. */
  viewerRole: string;
  /**
   * The version of the photo for `GET /api/accounts/{accountId}/photo?v=`. Null when the member has no photo.
   * @nullable
   */
  photoVersion: string | null;
}
