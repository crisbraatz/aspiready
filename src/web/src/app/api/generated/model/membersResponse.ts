import type { MemberResponse } from './memberResponse';

/**
 * One page of members, ordered by name.
 */
export interface MembersResponse {
  /** The members of the page. */
  items: MemberResponse[];
  /**
   * The page number, starting at 1.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  page: number | string;
  /**
   * The number of members per page.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  pageSize: number | string;
  /**
   * The number of members in the list.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  total: number | string;
  /** The role of the signed-in account in the organization, either `administrator` or `member`. */
  viewerRole: string;
}
