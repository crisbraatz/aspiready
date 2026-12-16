export type ListNotesParams = {
  /** The text to look for in the title, up to 120 characters. */
  search?: string;
  /**
   * The page number, starting at 1. Smaller values count as 1.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  page?: number | string;
};
