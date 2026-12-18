# Account recovery

Because Aspiready is passkey-only, losing an authenticator requires a structured recovery ceremony rather than a password reset. Recovery proves account ownership with two factors — a 6-digit e-mail verification code plus a one-time recovery key — then replaces the passkey (and TOTP secret, if enabled) in a single atomic transaction.

## Recovery key generation and regeneration

Every account holds one 160-bit recovery key (`RecoveryKeyGenerator`: 20 random bytes encoded in 32-character Crockford Base32, formatted as eight 4-character hyphenated groups). Only the SHA-256 hash (`RecoveryKeyHash`) is stored on `Account` (`AspNetUsers`), alongside `RecoveryKeyCreatedAt` and `RecoveryKeyAcknowledgedAt`.

- **When generated**: Generated automatically when a user creates their account during invitation acceptance (`AcceptInvitationHandler`), rotated automatically on recovery completion, and rotated on demand via regeneration. The plaintext key is returned once (`Cache-Control: no-store`).
- **Acknowledgment**: `POST /api/account/recovery-key/acknowledgment` records that the user confirmed saving the key (`RecoveryKeyAcknowledged` audit).
- **Regeneration**: `POST /api/account/recovery-key` requires a `recoveryKey.regenerate` sensitive operation grant. Under `AccountRowLock`, it consumes the grant, deletes any in-flight `AccountRecoveries` for the account (preventing completion with an older key), stores the new hash, clears `RecoveryKeyAcknowledgedAt`, writes a `RecoveryKeyRegenerated` audit entry, and queues a security notification email. Active device sessions remain intact.

## Recovery flow

All recovery state lives in `AccountRecoveries` (`AccountRecovery`, 15-minute lifetime per stage) and is bound to the browser via the Data-Protected `__Host-aspiready-recovery` cookie (`HttpOnly`, `Secure`, `SameSite=Strict`, purpose `"Accounts.Recovery.State"`). That cookie is accepted only by `/api/auth/recovery/**` endpoints and never authenticates `/api/account/**`.

1. **Request code** (`POST /api/auth/recovery`, rate limit `RecoveryRequests` 10 / 15 min per IP): enumeration-safe — every syntactically valid address receives `202 Accepted` and a recovery cookie. A silent per-address Valkey budget (`RecoveryEmail`, 3 / 1 hour via `RecoveryDeliveryLimit`) prevents email flooding without disclosing account existence (failing closed with `503 rateLimit.unavailable` if Valkey is unreachable). `SendRecoveryCodeEmailHandler` in the worker verifies account eligibility, mints a 6-digit CSPRNG code, sends a localized email (no action link), stores `SHA-256("{recoveryId:N}:{code}")`, and audits `RecoveryCodeSent`.
   - `POST /api/auth/recovery/code` resends after the 60-second cooldown (`429 recovery.resendTooSoon` with `Retry-After`), invalidating the previous code hash while preserving `FailedAttempts`.
   - `GET` and `DELETE /api/auth/recovery` inspect or cancel the active ceremony.
2. **Verify proof** (`POST /api/auth/recovery/proof`, rate limit `RecoveryVerification` 10 / 15 min per IP): requires both the 6-digit code and the recovery key together. Attempts are reserved atomically (max 5). Both hashes are compared in constant time (`TokenHasher.AreEqual`) using a non-short-circuiting check, even for unknown accounts. A 5th failure deletes the recovery row and cookie (`400 recovery.attemptsExhausted`) and routes the user to the support contacts screen. Success advances `Stage` to `SessionOpen`, rotates `StateVersion`, captures `TotpRequired = account.TwoFactorEnabled`, extends expiry by 15 minutes, audits `RecoveryProofAccepted`, and reissues antiforgery.
3. **Register replacement passkey** (`POST /api/auth/recovery/passkey-creation-options` and `POST /api/auth/recovery/passkey`): creates passkey options with `excludeCredentials` stripped so the same authenticator can register a replacement credential. The verified passkey is staged in `AccountRecovery.PendingPasskey` (`jsonb`) without removing existing passkeys yet.
4. **Rotate TOTP when enabled**: if `TotpRequired` is `true`, `POST /api/auth/recovery/totp` generates a fresh authenticator secret, encrypts it under Data Protection purpose `("Accounts.Recovery.PendingTotpKey", recoveryId)`, and returns a server-rendered SVG QR code and manual key. `POST /api/auth/recovery/totp/confirmation` verifies a 6-digit code via `TotpCodeVerifier.VerifyPendingAsync` (max 5 attempts; a 5th failure clears `PendingTotpKey` so the user restarts with a new secret).
5. **Complete recovery** (`POST /api/auth/recovery/completion`): acquires `AccountRowLock` (`FOR UPDATE`), verifies the account is active and all required replacement credentials are staged, then atomically:
   - Deletes all `AccountRecoveries` for the account.
   - Replaces all `AspNetUserPasskeys` with the staged passkey and (when TOTP is enabled) replaces the encrypted authenticator key.
   - Rotates the recovery key, `SecurityStamp`, and `ConcurrencyStamp`.
   - Revokes every `DeviceSession`, `SignInChallenge`, and `SensitiveOperationGrant` for the account (plus any prior cookie session), then starts one fresh `DeviceSession`.
   - Writes `AccountRecovered` and `SignedIn` audit entries and queues a localized `AccountRecovered` security notification email.
   - Sets `__Host-aspiready-session`, deletes `__Host-aspiready-recovery`, reissues antiforgery, and returns the new recovery key once (`201 Created`).

## Configurable support contacts

Users who lose their recovery key or exhaust proof attempts are directed to `/{locale}/recovery/support` (`RecoverySupportPage`), which loads operator-configured contacts from `GET /api/support?language=<code>` (`GetSupportContactsEndpoint`).

- **Configuration** (`SupportOptions`, validated at startup by `SupportOptionsValidator`):
  - `Support:Email` (`Support__Email`): optional email address (up to 254 characters).
  - `Support:Url` (`Support__Url`, mapped to `SupportOptions.Link`): optional absolute `http`/`https` help URL.
  - `Support:Message:{en|pt-BR|es}`: optional localized guidance text (up to 500 characters per supported language).
- When neither email nor URL is configured, both the web page (`app-support-contacts`) and security notification emails (`SupportContactLines`) fall back to a localized message instructing the user to contact the installation administrator. See [Account recovery deployment settings](../deploy.md#account-recovery).

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Core/Features/Accounts/Recovery/AccountRecovery.cs` | `AccountRecoveries` entity (15-min TTL, 60-s resend, 5 attempts) |
| `src/Aspiready.Core/Features/Accounts/Recovery/RecoveryCode.cs` | 6-digit CSPRNG code generation and scoped SHA-256 hashing |
| `src/Aspiready.Core/Features/Accounts/Recovery/SendRecoveryCodeEmail/SendRecoveryCodeEmailHandler.cs` | Worker eligibility check, code minting, and email dispatch |
| `src/Aspiready.Core/Features/Accounts/Recovery/VerifyRecoveryProof/VerifyRecoveryProofHandler.cs` | Constant-time dual-proof verification and stage transition |
| `src/Aspiready.Core/Features/Accounts/Recovery/CompleteRecovery/CompleteRecoveryHandler.cs` | Atomic credential swap, key rotation, session revocation, and notification |
| `src/Aspiready.Api/Features/Accounts/Recovery/RecoveryCookie.cs` | `__Host-aspiready-recovery` Data-Protected state cookie |
| `src/Aspiready.Api/Features/Accounts/Recovery/RecoveryDeliveryLimit.cs` | Silent per-address hourly email budget (`RecoveryEmail`) |
| `src/Aspiready.Core/Features/Accounts/RecoveryKey/RecoveryKeyGenerator.cs` | 160-bit Crockford Base32 recovery key generator and normalizer |
| `src/Aspiready.Core/Features/Accounts/RecoveryKey/RegenerateRecoveryKey/RegenerateRecoveryKeyHandler.cs` | Grant-gated key rotation and cancellation of open recoveries |
| `src/Aspiready.Core/Features/Platform/Support/SupportOptions.cs` | `Support:Email`, `Support:Url`, and `Support:Message:*` options |
| `src/Aspiready.Api/Features/Platform/Support/GetSupportContacts/GetSupportContactsEndpoint.cs` | Anonymous `GET /api/support` endpoint |
| `src/web/src/app/features/accounts/recovery/recovery-support-page/recovery-support-page.ts` | Recovery support fallback page (`/{locale}/recovery/support`) |
