export type ListPlatformOrganizationsParams = {
  /**
   * The page number, starting at 1. Smaller values count as 1.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  page?: number | string;
  /**
   * The number of organizations per page. It defaults to 20 and is limited to 1 through 20.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  pageSize?: number | string;
};
