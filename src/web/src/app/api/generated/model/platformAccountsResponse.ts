import type { PlatformAccountResponse } from './platformAccountResponse';

/**
 * One page of accounts, ordered by name.
 */
export interface PlatformAccountsResponse {
  /** The accounts of the page. */
  items: PlatformAccountResponse[];
  /**
   * The page number, starting at 1.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  page: number | string;
  /**
   * The number of accounts per page, always 20.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  pageSize: number | string;
  /**
   * The number of accounts that match the search and the status filter.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  total: number | string;
}
