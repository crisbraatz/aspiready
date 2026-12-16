/**
 * A person as an organization feature labels them.
 */
export interface OrganizationPersonResponse {
  /** Either `active` (a current member), `former` (removed, blocked or never a member of the organization) or `deleted` (the account was deleted). */
  state: string;
  /**
   * The identifier of the account. Null unless the person is active.
   * @nullable
   */
  accountId: string | null;
  /**
   * The name of the person. Null unless the person is active.
   * @nullable
   */
  name: string | null;
  /**
   * The version of the photo for `GET /api/accounts/{accountId}/photo?v=`. Null when the person is not active or has no photo.
   * @nullable
   */
  photoVersion: string | null;
}
