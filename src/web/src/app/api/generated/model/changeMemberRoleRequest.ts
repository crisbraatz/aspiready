/**
 * The new role of a member.
 */
export interface ChangeMemberRoleRequest {
  /**
   * Either `administrator` or `member`.
   * @nullable
   */
  role: string | null;
}
