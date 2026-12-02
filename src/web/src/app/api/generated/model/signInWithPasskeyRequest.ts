/**
 * The passkey assertion the browser produced.
 */
export interface SignInWithPasskeyRequest {
  /** The JSON of the `PublicKeyCredential` returned by `navigator.credentials.get` (`toJSON()`). */
  credential: string;
}
