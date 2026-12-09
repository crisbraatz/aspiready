import type { PlatformOrganizationInvitationResponse } from './platformOrganizationInvitationResponse';

/**
 * One page of the pending member invitations of an organization, newest first.
 */
export interface PlatformOrganizationInvitationsResponse {
  /** The invitations of the page. */
  items: PlatformOrganizationInvitationResponse[];
  /**
   * The page number, starting at 1.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  page: number | string;
  /**
   * The number of invitations per page, always 20.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  pageSize: number | string;
  /**
   * The number of pending invitations.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  total: number | string;
}
