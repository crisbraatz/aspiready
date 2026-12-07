/**
 * The new passkey of the account being recovered.
 */
export interface RegisterRecoveryPasskeyRequest {
  /** The result of `navigator.credentials.create` converted with `toJSON()` and serialized as a JSON string. */
  credential: string;
}
