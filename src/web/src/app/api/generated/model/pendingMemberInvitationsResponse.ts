import type { PendingMemberInvitationResponse } from './pendingMemberInvitationResponse';

/**
 * One page of pending member invitations, newest first.
 */
export interface PendingMemberInvitationsResponse {
  /** The invitations of the page. */
  items: PendingMemberInvitationResponse[];
  /**
   * The page number, starting at 1.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  page: number | string;
  /**
   * The number of invitations per page.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  pageSize: number | string;
  /**
   * The number of pending invitations of the organization.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  total: number | string;
}
