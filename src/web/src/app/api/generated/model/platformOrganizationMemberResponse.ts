/**
 * A member of an organization.
 */
export interface PlatformOrganizationMemberResponse {
  /** The identifier of the account. */
  accountId: string;
  /** The account name. */
  name: string;
  /** The account e-mail address. */
  email: string;
  /** Either `administrator` or `member`. */
  role: string;
  /** Either `active` or `blocked`. Removed members are not listed. */
  status: string;
}
