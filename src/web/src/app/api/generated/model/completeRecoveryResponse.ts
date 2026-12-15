/**
 * The result of completing the recovery.
 */
export interface CompleteRecoveryResponse {
  /** The new recovery key in groups of four characters. It is shown once and only its hash is stored. */
  recoveryKey: string;
  /** The language of the account (the configured language in single-language installations): `en`, `pt-BR` or `es`. */
  language: string;
  /** Either `System`, `Light` or `Dark`. */
  appearance: string;
}
