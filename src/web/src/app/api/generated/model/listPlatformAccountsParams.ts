export type ListPlatformAccountsParams = {
  /** The text to look for in the name or the e-mail address, up to 100 characters. */
  search?: string;
  /** Either `all` (the default), `active`, or `blocked`. */
  status?: string;
  /**
   * The page number, starting at 1. Smaller values count as 1.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  page?: number | string;
};
