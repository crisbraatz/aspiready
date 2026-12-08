import type { PlatformOrganizationResponse } from './platformOrganizationResponse';

/**
 * One page of organizations, newest first.
 */
export interface PlatformOrganizationsResponse {
  /** The organizations of the page. */
  items: PlatformOrganizationResponse[];
  /**
   * The page number, starting at 1.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  page: number | string;
  /**
   * The number of organizations per page, from 1 to 100.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  pageSize: number | string;
  /**
   * The number of organizations of the installation.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  total: number | string;
  /** Whether the installation accepts more than one organization. */
  allowMultiple: boolean;
}
