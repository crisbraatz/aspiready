import type { PlatformOrganizationMemberResponse } from './platformOrganizationMemberResponse';

/**
 * One page of the members of an organization, ordered by name.
 */
export interface PlatformOrganizationMembersResponse {
  /** The members of the page. */
  items: PlatformOrganizationMemberResponse[];
  /**
   * The page number, starting at 1.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  page: number | string;
  /**
   * The number of members per page, always 20.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  pageSize: number | string;
  /**
   * The number of active and blocked members.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  total: number | string;
}
