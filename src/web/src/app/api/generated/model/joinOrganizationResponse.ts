/**
 * The result of joining an organization.
 */
export interface JoinOrganizationResponse {
  /** The organization the account now administers. The client continues to its configuration. */
  organizationId: string;
}
