import type { JsonElement } from './jsonElement';

/**
 * The grant that was started and the passkey options that continue the ceremony.
 */
export interface BeginGrantResponse {
  /** The id to send with the following steps and with the operation itself. */
  grantId: string;
  /** The WebAuthn request options, restricted to the passkeys of the signed-in account. The browser passes them to `PublicKeyCredential.parseRequestOptionsFromJSON`. */
  passkeyOptions: JsonElement;
}
