/**
 * The organization to create and the person who will configure it.
 */
export interface CreateOrganizationRequest {
  /**
   * The organization name; whitespace is trimmed and collapsed, 1 to 100 characters, unique ignoring case.
   * @nullable
   */
  name: string | null;
  /**
   * A single e-mail address of at most 256 characters, with no display name.
   * @nullable
   */
  responsibleEmail: string | null;
  /**
   * The language of the invitation e-mail: `en`, `pt-BR` or `es`. Ignored in single-language installations.
   * @nullable
   */
  language: string | null;
}
