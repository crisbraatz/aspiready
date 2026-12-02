/**
 * How the site is localized.
 */
export interface LocalizationSettingsResponse {
  /** Either `single` (one fixed language) or `multi` (the visitor can switch language). */
  mode: string;
  /** The languages the site offers, as locale codes such as `en`, `pt-BR` and `es`. */
  languages: string[];
  /** The language used when the visitor has not chosen one. */
  defaultLanguage: string;
}
