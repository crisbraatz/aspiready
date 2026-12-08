import type { MyOrganizationResponse } from './myOrganizationResponse';

/**
 * The organizations the signed-in account administers.
 */
export interface MyOrganizationsResponse {
  /** The organizations, oldest first. */
  items: MyOrganizationResponse[];
}
