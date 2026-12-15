/**
 * The preferences of the account that just signed in.
 */
export interface VerifySignInCodeResponse {
  /** The language of the account (the configured language in single-language installations): `en`, `pt-BR` or `es`. */
  language: string;
  /** Either `System`, `Light` or `Dark`. */
  appearance: string;
}
