/**
 * The new authenticator key, ready to be added to an authenticator app.
 */
export interface TotpEnrollmentResponse {
  /** An `image/svg+xml` data URI with the QR code of the key. Show it in an image element. */
  qrCode: string;
  /** The same key in groups of four characters, for typing it by hand. */
  manualKey: string;
  /** The name the authenticator app shows for this service. */
  issuer: string;
  /** The account name the authenticator app shows. */
  accountLabel: string;
}
