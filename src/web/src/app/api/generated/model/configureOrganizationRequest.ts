/**
 * The configuration of an organization.
 */
export interface ConfigureOrganizationRequest {
  /**
   * The organization name; whitespace is trimmed and collapsed, 1 to 100 characters, unique ignoring case.
   * @nullable
   */
  name: string | null;
}
