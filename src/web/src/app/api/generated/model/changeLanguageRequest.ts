/**
 * The language of pages and e-mails for the signed-in account.
 */
export interface ChangeLanguageRequest {
  /**
   * Either `en`, `pt-BR` or `es`. In single-language installations only the configured language is accepted.
   * @nullable
   */
  language: string | null;
}
