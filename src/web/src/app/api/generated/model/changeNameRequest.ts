/**
 * The new name of the signed-in account.
 */
export interface ChangeNameRequest {
  /**
   * The display name; whitespace is trimmed and collapsed, 1 to 100 characters.
   * @nullable
   */
  name: string | null;
}
