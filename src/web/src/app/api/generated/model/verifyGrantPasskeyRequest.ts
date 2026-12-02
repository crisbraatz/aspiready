/**
 * The passkey assertion of the grant ceremony.
 */
export interface VerifyGrantPasskeyRequest {
  /** The JSON of the `PublicKeyCredential` returned by `navigator.credentials.get` (`toJSON()`). */
  credential: string;
}
