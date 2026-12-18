# Authentication and sessions

Aspiready uses passkey-only authentication backed by ASP.NET Core Identity and server-side device sessions stored in PostgreSQL. Every authenticated request validates the session against the database with no in-memory session cache, so sign-out, account blocking, and recovery take effect immediately.

## Passkey-only sign-in

Accounts have no passwords and no password-reset path. `PlatformDbContext` configures ASP.NET Core Identity 10 (`IdentitySchemaVersions.Version3`) with `PlatformUserStore` and `SignInManager<Account>` strictly for WebAuthn options, attestation, and assertion — Identity's default cookie handler and `SecurityStampValidator` are not used.

- **Relying party settings**: `Passkeys:ServerDomain` (`PasskeySettings`, validated at startup; `"localhost"` locally). Both `UserVerificationRequirement` and `ResidentKeyRequirement` are `"required"`, so every passkey is a discoverable credential verified by the authenticator.
- **Ceremony endpoints**:
  - `POST /api/auth/sign-in/passkey-options` issues discoverable-credential request options and stores a 5-minute single-use `PasskeyChallenge` (hashed with SHA-256).
  - `POST /api/auth/sign-in` verifies the assertion via `PasskeyAssertion.VerifyAsync`, confirms `Account.Status == Active`, `EmailConfirmed == true`, and `IsUserVerified == true`, atomically consumes the `PasskeyChallenge`, and updates the passkey counter. Any failure returns the same `400 signIn.failed` response.
  - When TOTP is off, sign-in creates a `DeviceSession`, ends any prior session carried by the request cookie, and writes `__Host-aspiready-session`. When TOTP is on, it starts a 5-minute `SignInChallenge` (`__Host-aspiready-sign-in`) instead; see [TOTP](totp.md).
- **Registration paths**: Passkeys are registered only when accepting an invitation (`POST /api/invitations/current/acceptance`) or replacing credentials during [account recovery](account-recovery.md). Identity's internal ceremony cookie is `__Host-aspiready-passkey-state` (`HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/`).

## Server-side device sessions

Sessions live in the `DeviceSessions` table (`DeviceSession` entity, ADR 0025). Each row holds a UUIDv7 `Id`, `AccountId`, SHA-256 `TokenHash`, parsed `Browser` and `OperatingSystem` labels (never the raw `User-Agent` or IP address), `CreatedAt`, and `LastUsedAt`.

- **Cookie**: `__Host-aspiready-session` holds a 256-bit CSPRNG `Base64Url` token (`SessionToken`) with `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/`, and `MaxAge = Sessions:AbsoluteLifetime`.
- **Per-request verification**: The default `"Session"` scheme (`SessionAuthenticationHandler` -> `SessionAuthenticator.AuthenticateAsync`) hashes the cookie and executes a single indexed `AsNoTracking()` join against `DeviceSessions` and `AspNetUsers` on every request with no cache. Inactive accounts or expired sessions return `401 authentication.required`.
- **Lifetimes & throttled sliding writes**: Configured via `Sessions:IdleTimeout` (default `08:00:00`) and `Sessions:AbsoluteLifetime` (default `1.00:00:00`, validated `>= IdleTimeout`). `DeviceSession.LastUsedAt` and `Account.LastAccessAt` are updated only when at least 5 minutes have passed since the last write (`LastUsedWriteInterval`).
- **Background purge**: `AuthenticationStatePurgeService` in the worker runs every `Maintenance:PurgeInterval` (default 15 minutes) to delete expired `DeviceSessions`, `SignInChallenges`, `PasskeyChallenges`, `SensitiveOperationGrants` (and consumed/failed grants older than 1 hour), `TotpCodeUses`, abandoned pending TOTP keys, `AccountRecoveries`, and `AccountEmailChanges`.

## Single-use sensitive operation grants

High-impact actions require a fresh, single-use `SensitiveOperationGrant` (`SensitiveOperationGrants`, 5-minute TTL, max 5 TOTP attempts) bound to an account, action, and resource:

1. `POST /api/account/grants` begins the grant and returns passkey options scoped to the caller's passkeys.
2. `POST /api/account/grants/{grantId}/passkey` verifies the passkey with user verification (`Granted` immediately if TOTP is off, or `PasskeyVerified` if TOTP is on).
3. `POST /api/account/grants/{grantId}/code` completes the TOTP step when enabled.

Consuming endpoints read `grantId` from the JSON request body (never a header or cookie), return `403 grant.required` / `403 grant.invalid` when missing or unusable, and atomically consume the row via `SensitiveOperationGrantConsumer.ConsumeAsync`. The 7 protected operations (`SensitiveOperations`) are `totp.enable`, `totp.disable`, `recoveryKey.regenerate`, `platformAdministrator.grant`, `platformAdministrator.revoke`, `email.change`, and `account.delete`.

## Session listing and revocation

- `GET /api/account/sessions` lists up to 100 live sessions (current session first, then newest `LastUsedAt`).
- `DELETE /api/account/sessions/{sessionId}` revokes a single session (`404 session.notFound` if missing or owned by another account); `POST /api/account/sessions/end-others` revokes all sessions except the current one. Neither requires a sensitive grant.
- `POST /api/auth/sign-out` deletes the current session row, clears `__Host-aspiready-session`, and reissues an anonymous antiforgery token.
- All sessions (and pending challenges/grants) are automatically revoked on account block/unblock (`AccountSessionsEnder`), account deletion (`AccountErasure`), and account recovery completion.

## Antiforgery and response caching

State-changing API endpoints are protected by `AntiforgeryEndpointFilter` (`400 antiforgery.invalid`). The server uses `__Host-aspiready-antiforgery` (`Secure`, `SameSite=Strict`) together with the readable `XSRF-TOKEN` cookie (`SameSite=Strict`, `Secure`) and validates the `X-XSRF-TOKEN` header. Clients fetch initial tokens via `GET /api/antiforgery/token`, and the server reissues tokens automatically whenever `HttpContext.User` changes (sign-in, TOTP challenge, sign-out, and recovery). `NoStoreMiddleware` sets `Cache-Control: no-store` on sensitive API prefixes.

## Data Protection key ring encryption at rest

ASP.NET Core Data Protection keys (`SetApplicationName("aspiready")`) are persisted in PostgreSQL (`DataProtectionKeys` on `PlatformDbContext`) and encrypted at rest with AES-256-GCM using the .NET 10 BCL `AesGcm` class (ADR 0030).

- **Configuration**: `DataProtection:KeyEncryptionKey` (`DATA_PROTECTION_KEY` in Compose) is required in every environment and must decode to a non-zero 32-byte Base64 key; startup fails closed otherwise. Optional comma-separated `DataProtection:PreviousKeyEncryptionKeys` (`DATA_PROTECTION_PREVIOUS_KEYS`) enables zero-downtime key rotation (see [Rotating `DATA_PROTECTION_KEY`](../deploy.md#rotating-data_protection_key)). AppHost generates and persists a random 32-byte key for local development.
- **Strict enforcement**: `AesGcmXmlEncryptor` encrypts each key descriptor with a random 96-bit nonce, 128-bit tag, and AAD `aspiready:dataprotection:v1:<keyId>` (where `keyId` is the first 8 bytes of `SHA256(key)` in hex) and zeroes key/plaintext buffers after use. `StrictEncryptedXmlRepository` rejects plaintext `<masterKey>` entries or untrusted decryptor types on both read and write with no fallback.

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Api/Infrastructure/IdentityExtensions.cs` | Passkey options, `"Session"` scheme, antiforgery cookies |
| `src/Aspiready.Api/Infrastructure/Sessions/SessionAuthenticationHandler.cs` | Per-request session authentication handler |
| `src/Aspiready.Api/Infrastructure/Sessions/SessionCookie.cs` | `__Host-aspiready-session` cookie attributes and helpers |
| `src/Aspiready.Core/Features/Accounts/Sessions/SessionAuthenticator.cs` | Uncached DB lookup and 5-minute sliding `LastUsedAt` update |
| `src/Aspiready.Core/Features/Accounts/Sessions/SessionOptions.cs` | `Sessions:IdleTimeout` and `Sessions:AbsoluteLifetime` |
| `src/Aspiready.Core/Features/Accounts/Grants/SensitiveOperations.cs` | Registry of the 7 grant-protected actions |
| `src/Aspiready.Core/Features/Accounts/Grants/SensitiveOperationGrantConsumer.cs` | Atomic single-use grant consumption |
| `src/Aspiready.Api/Infrastructure/AntiforgeryEndpointFilter.cs` | Enforces `X-XSRF-TOKEN` on state-changing requests |
| `src/Aspiready.Api/Infrastructure/NoStoreMiddleware.cs` | Applies `Cache-Control: no-store` on sensitive API paths |
| `src/Aspiready.Api/Infrastructure/DataProtection/AesGcmXmlEncryptor.cs` | AES-256-GCM encryption of Data Protection keys |
| `src/Aspiready.Api/Infrastructure/DataProtection/StrictEncryptedXmlRepository.cs` | Rejects unencrypted keys or untrusted decryptors |
| `src/Aspiready.Worker/Maintenance/AuthenticationStatePurgeService.cs` | Periodic cleanup of expired sessions, challenges, and grants |
