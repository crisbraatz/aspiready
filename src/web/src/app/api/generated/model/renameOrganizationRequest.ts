/**
 * The new name of an organization.
 */
export interface RenameOrganizationRequest {
  /**
   * The organization name; whitespace is trimmed and collapsed, 1 to 100 characters, unique ignoring case.
   * @nullable
   */
  name: string | null;
}
