/**
 * How to reach the people who run this installation.
 */
export interface SupportContactsResponse {
  /**
   * The support e-mail address, or `null` when none is configured.
   * @nullable
   */
  email: string | null;
  /**
   * The support web address, or `null` when none is configured.
   * @nullable
   */
  link: string | null;
  /**
   * A message written by the administrator in the requested language, or `null` when none is configured for it.
   * @nullable
   */
  message: string | null;
}
