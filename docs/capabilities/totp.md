# Time-based one-time passwords (TOTP)

Accounts can enable a TOTP authenticator app as a second factor on top of passkey sign-in and sensitive operation grants. Secrets are encrypted at rest with ASP.NET Core Data Protection, QR codes are rendered server-side as inline SVG data URIs, and used codes are tracked in PostgreSQL to prevent replay.

## Enrollment and server-rendered QR codes

Enabling TOTP requires a fresh sensitive operation grant for `totp.enable` (see [Authentication and sessions](authentication-and-sessions.md)).

1. **Begin enrollment** (`POST /api/account/totp/enrollment`, rate limit `Grants`): checks that the `totp.enable` grant is usable without consuming it yet, rejects accounts that already have TOTP enabled (`409 totp.alreadyEnabled`), and calls `userManager.ResetAuthenticatorKeyAsync`.
   - `PlatformUserStore.SetAuthenticatorKeyAsync` encrypts the secret with Data Protection purpose `"Accounts.Totp.AuthenticatorKey"` before writing it to `AspNetUserTokens`.
   - `TotpAuthenticatorContent` builds the `otpauth://totp/<issuer>:<email>?secret=...&issuer=...&digits=6&period=30` URI, groups the manual key into 4-character blocks (`TotpKeyFormat.Group`), and renders the QR code via `TotpQrCode.RenderSvg`.
   - `TotpQrCode` uses `Net.Codecrete.QrCodeGenerator` `3.2.1` (ADR 0024) with medium error correction and a 4-module border, returning a `data:image/svg+xml;base64,...` URI rendered in an `<img>` element rather than injected HTML. Responses carry `Cache-Control: no-store`.
2. **Confirm enrollment** (`POST /api/account/totp/enrollment/confirmation`, rate limit `TotpVerification`): verifies the 6-digit code with `TotpCodeVerifier.VerifyAsync`, atomically consumes the `totp.enable` grant, sets `TwoFactorEnabled = true`, writes a `TotpEnabled` audit entry, and queues a localized security notification email. If the grant expired before confirmation, the pending authenticator key is discarded immediately; abandoned pending keys are also purged by the worker maintenance job.

## Issuer configuration

`TotpOptions` binds from `Totp:Issuer` (`Totp__Issuer`) and validates at startup that the value is non-whitespace. When left unset, it defaults to `ProductIdentity.Current.Display`, read from the embedded root `product.json` (`"aspiready"` until you run `rename.cs`).

## Code replay protection

Verified 6-digit codes (30-second period, spaces stripped, checked by Identity's `AuthenticatorTokenProvider<Account>`) cannot be reused within the 5-minute `TotpCodeVerifier.ReplayWindow`.

- `TotpCodeUses` stores `(AccountId, CodeHash)` as a composite primary key alongside `UsedAt` and an indexed `ExpiresAt`. `CodeHash` is the SHA-256 Base64 digest of the normalized 6-digit code (`TokenHasher.Hash`).
- `TotpCodeVerifier.ClaimAsync` inserts with `ON CONFLICT ("AccountId", "CodeHash") DO NOTHING`. Only a 1-row insert succeeds; replaying the same code returns `400 totp.codeInvalid`.
- `PurgeExpiredAuthenticationStateHandler` removes expired `TotpCodeUses` rows every `Maintenance:PurgeInterval` (default 15 minutes).

## Sign-in, sensitive grants, and recovery verification

- **Sign-in step-up**: When `TwoFactorEnabled` is `true`, passkey sign-in creates a 5-minute `SignInChallenge` (max 5 failed attempts) and writes the Data-Protected `__Host-aspiready-sign-in` cookie (`HttpOnly`, `Secure`, `SameSite=Strict`). Clients inspect or cancel the challenge via `GET`/`DELETE /api/auth/sign-in/challenge` and submit the 6-digit code to `POST /api/auth/sign-in/challenge/code` (rate-limited per IP and account via `SignInChallengeRateLimitAccountSource`). Attempts are reserved atomically in SQL before checking the code; the 5th failure deletes the challenge and cookie.
- **Sensitive operation grants**: When TOTP is enabled, `POST /api/account/grants/{grantId}/passkey` transitions the grant to `PasskeyVerified` (`{ totpRequired: true }`). Calling `POST /api/account/grants/{grantId}/code` reserves an attempt (max 5), verifies the TOTP code, and transitions the grant to `Granted`.
- **Account recovery rotation**: During [account recovery](account-recovery.md), `TotpCodeVerifier.VerifyPendingAsync` uses `PendingAuthenticatorKeyScope` (an `AsyncLocal` lease checked by `PlatformUserStore.GetAuthenticatorKeyAsync`) so Identity verifies the replacement secret without overwriting the live authenticator key until recovery completes.

## Disabling TOTP

`POST /api/account/totp/disable` requires a consumed `totp.disable` sensitive operation grant — which itself demands both a passkey assertion and a valid TOTP code because TOTP is active. Disabling removes the encrypted `AuthenticatorKey` token from `AspNetUserTokens`, sets `TwoFactorEnabled = false`, writes a `TotpDisabled` audit entry, and sends a localized security notification email. Existing device sessions remain active.

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Core/Features/Accounts/Totp/TotpOptions.cs` | `Totp:Issuer` option defaulting to `ProductIdentity.Current.Display` |
| `src/Aspiready.Core/Features/Accounts/Totp/TotpQrCode.cs` | Server-side SVG QR rendering via `Net.Codecrete.QrCodeGenerator` |
| `src/Aspiready.Core/Features/Accounts/Totp/TotpAuthenticatorContent.cs` | Builds `otpauth://` URI, grouped manual key, and QR data URI |
| `src/Aspiready.Core/Features/Accounts/Totp/TotpCodeUse.cs` | `TotpCodeUses` replay-protection entity |
| `src/Aspiready.Core/Features/Accounts/Totp/TotpCodeVerifier.cs` | Code verification, pending-key verification, and 5-minute atomic replay claim |
| `src/Aspiready.Core/Infrastructure/Identity/PlatformUserStore.cs` | Data Protection encryption of `AuthenticatorKey` and pending-key scope hook |
| `src/Aspiready.Core/Infrastructure/Identity/PendingAuthenticatorKeyScope.cs` | `AsyncLocal` lease for verifying pending recovery TOTP secrets |
| `src/Aspiready.Core/Features/Accounts/Totp/StartTotpEnrollment/StartTotpEnrollmentHandler.cs` | Starts TOTP enrollment and returns QR/manual setup details |
| `src/Aspiready.Core/Features/Accounts/Totp/ConfirmTotpEnrollment/ConfirmTotpEnrollmentHandler.cs` | Confirms enrollment, consumes grant, enables TOTP, audits, and notifies |
| `src/Aspiready.Core/Features/Accounts/Totp/DisableTotp/DisableTotpHandler.cs` | Removes authenticator key, disables TOTP, keeps sessions, audits, and notifies |
| `src/Aspiready.Core/Features/Accounts/SignIn/VerifySignInCode/VerifySignInCodeHandler.cs` | Sign-in TOTP verification with 5-attempt atomic cap |
| `src/Aspiready.Core/Features/Accounts/Grants/VerifyGrantCode/VerifyGrantCodeHandler.cs` | Sensitive-grant TOTP verification with 5-attempt atomic cap |
| `product.json` | Product display name embedded as default `Totp:Issuer` |
