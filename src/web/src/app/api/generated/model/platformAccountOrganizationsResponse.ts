import type { PlatformAccountOrganizationResponse } from './platformAccountOrganizationResponse';

/**
 * One page of the organizations of an account, ordered by name.
 */
export interface PlatformAccountOrganizationsResponse {
  /** The organizations of the page. */
  items: PlatformAccountOrganizationResponse[];
  /**
   * The page number, starting at 1.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  page: number | string;
  /**
   * The number of organizations per page, always 20.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  pageSize: number | string;
  /**
   * The number of organizations the account belongs to.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  total: number | string;
}
