/**
 * The appearance of the pages for the signed-in account.
 */
export interface ChangeAppearanceRequest {
  /**
   * Either `System`, `Light` or `Dark`.
   * @nullable
   */
  appearance: string | null;
}
