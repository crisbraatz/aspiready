# Account recovery with e-mail code, recovery key and support contacts

Delivered 2026-12-07 · `tailor-add-feature`

## Problem

A person who lost every passkey (and possibly the authenticator app) cannot sign in, and the recovery key
saved at account creation had no use. Recovery must work without a password and without helping anyone
discover which e-mail addresses have an account.

## Solution

Recovery needs two proofs on one screen: a 6-digit code e-mailed to the account and the recovery key saved
earlier. It then opens a 15-minute restricted recovery session in which the person registers a new passkey
and, when TOTP is enabled, a new authenticator secret. Completion replaces the passkeys, the TOTP secret and
the recovery key in one transaction, ends every session and signs the person in. Account → Security gains a
recovery key section with "Generate new key" behind a sensitive-operation grant. When the proof cannot be
given, the support screen shows contacts from configuration.

## Flow

1. `/{locale}/sign-in` has "Lost access?" → `/{locale}/recovery` asks for the e-mail. The answer, the cookie
   and the work are identical for every valid address; only an active account with a confirmed e-mail gets
   a code, minted and sent by the Worker.
2. The proof page takes the code and the key together (key in any case, with or without hyphens or spaces).
   Resend is available after 60 s and replaces the code immediately. Five failures discard the recovery and
   show the support screen; "I don't have my key" opens it at any time.
3. A correct proof opens the session stage (15 minutes, state version rotated, antiforgery reissued). The
   recovery cookie is accepted only by `/api/auth/recovery/**`.
4. New passkey step: discoverable, user verification required, user handle = account id. The credential is
   held on the recovery row; the old passkeys keep working until completion.
5. New TOTP step, only when the account has TOTP: a new secret is shown and held encrypted; a correct code
   from it confirms it; five wrong codes start the step over with a new secret.
6. Completion (one transaction, account row locked): re-check active, replace passkeys and TOTP secret,
   rotate the recovery key (acknowledgment cleared), end every device session, sign-in challenge and grant of
   the account, delete every recovery of the account, start a device session, write `AccountRecovered`, queue
   the notification e-mail and return the new key once.
7. Key step: the key is shown once (Copy, "I saved my recovery key"); Continue stores the acknowledgment and
   opens the done step ("Go to Security"). This step has no language selector (user decision).
8. Account → Security: the Recovery key section shows the creation date and whether saving was confirmed;
   "Generate new key" runs a `recoveryKey.regenerate` grant ceremony, invalidates the old key immediately,
   keeps sessions, ends open recoveries of the account and shows the new key once.
9. The Worker purges expired recoveries (and the pending credentials in them) every `Maintenance:PurgeInterval`.

## Acceptance criteria

Test paths are relative to `tests/Aspiready.Tests/` (backend), `src/web/src/app/` (component) and
`src/web/e2e/` (e2e).

| AC | Given / When / Then | Proved by |
|---|---|---|
| AC1 | The sign-in page shows a keyboard-reachable "Lost access?" link to `/{locale}/recovery` in every locale. | `sign-in-page.spec.ts`; e2e `accounts/recovery.spec.ts` |
| AC2 | Any valid e-mail (active, blocked, unconfirmed, unknown) gets the same `202`, body shape and `__Host-aspiready-recovery` cookie attributes and the same generic page message; only an active, confirmed account receives the localized code e-mail (6 digits, 15 minutes). An invalid format answers `400` `recovery.email.format` before any lookup. | `Features/Accounts/Recovery/StartRecovery/StartRecoveryTests.cs`; `.../SendRecoveryCodeEmail/SendRecoveryCodeEmailTests.cs`; e2e `accounts/recovery.spec.ts` |
| AC3 | "Send a new code" is accepted only 60 s after the previous request (`429` `recovery.resendTooSoon` with `Retry-After`, for every e-mail alike); the page counts down; an accepted resend invalidates the previous code immediately; attempts are not reset. | `.../ResendRecoveryCode/ResendRecoveryCodeTests.cs`; `ResendRuleTests.cs`; `recovery-proof-page.spec.ts`; e2e `accounts/recovery.spec.ts` |
| AC4 | The correct current code plus the key moves the recovery to the session stage (15 minutes, rotated state version, antiforgery reissued) and opens the new-passkey step. | `.../VerifyRecoveryProof/VerifyRecoveryProofTests.cs`; `Features/Accounts/RecoveryKey/RecoveryKeyGeneratorTests.cs`; e2e `accounts/recovery.spec.ts` |
| AC5 | A wrong, expired or replaced code, a wrong key or an unknown account answers the same `400` `recovery.proofInvalid` with `attemptsRemaining`; the 5th failure answers `recovery.attemptsExhausted`, deletes state and cookie and shows the support contacts. Malformed code or key answers `400` field errors without spending an attempt. | `VerifyRecoveryProofTests.cs`; `recovery-proof-page.spec.ts`; e2e `accounts/recovery-support.spec.ts` |
| AC6 | `Support:Email`, `Support:Url`, `Support:Message:{en,pt-BR,es}` (all optional) feed the support screen: fixed lead sentence, the message for the page language, `mailto:` and URL links, or "Contact the administrator of this installation" when none is set. Invalid values stop the Api at startup naming the key, never the value. | `Features/Platform/Support/SupportOptionsValidatorTests.cs`; `Api/Features/Platform/GetSupportContactsTests.cs`; `support-contacts.spec.ts`; e2e `accounts/recovery-support.spec.ts` |
| AC7 | Only the recovery endpoints accept a recovery session; it never authenticates `/api/account/**` or sign-out (`401`); it ends after 15 minutes, on cancel or on completion; an expired or cancelled one answers `400` `recovery.invalid` and the page returns to the e-mail step. | `Features/Accounts/Recovery/RecoveryCookieIsolationTests.cs`; `recovery-stage-guard.spec.ts`; e2e `accounts/recovery.spec.ts` |
| AC8 | A new passkey (discoverable, user verification, user handle = account id) is held server-side as pending: old passkeys still sign in and the new one does not until completion; abandoning changes nothing on the account. | `.../RegisterRecoveryPasskey/RegisterRecoveryPasskeyTests.cs`; `Infrastructure/Identity/RecoveryPasskeyBehaviorTests.cs`; e2e `accounts/recovery.spec.ts` |
| AC9 | With TOTP enabled the session needs a new secret (QR, grouped key, `no-store`), held encrypted and confirmed by a code from it; five wrong codes discard it and start over; the old TOTP works until completion. Without TOTP the step is skipped and `POST /totp` answers `409` `recovery.totpNotRequired`. | `.../RecoveryTotp/RecoveryTotpTests.cs`; `Infrastructure/Identity/PendingAuthenticatorKeyTests.cs`; e2e `accounts/recovery-totp.spec.ts` |
| AC10 | Completion is atomic: account re-checked active; every old passkey removed and the new one stored; TOTP replaced when applicable; recovery key rotated and acknowledgment cleared; every session, sign-in challenge, grant and other recovery of the account ended; a device session started; `AccountRecovered` audited; notification queued; key returned once. Missing pieces answer `409` `recovery.incomplete` and change nothing; a forced failure rolls back. | `.../CompleteRecovery/CompleteRecoveryTests.cs`; `Infrastructure/Identity/AccountCredentialReplacementTests.cs`; `Features/Accounts/Maintenance/PurgeExpiredAuthenticationState/*` |
| AC11 | The key step shows the new key once (monospace, groups of 4, accessible name, Copy with status); "I saved my recovery key" enables Continue, which stores the acknowledgment and opens the done step; reloading never shows the key again. | `recovery-key-step-page.spec.ts`; `recovery-key-display.spec.ts`; e2e `accounts/recovery.spec.ts` |
| AC12 | After completion an old passkey answers `signIn.failed`, an old TOTP code fails, every previous session cookie answers `401`, the old key fails a new recovery and the new credentials sign in. | `CompleteRecoveryTests.cs`; e2e `accounts/recovery-totp.spec.ts` |
| AC13 | "Generate new key" runs the `recoveryKey.regenerate` ceremony (passkey plus TOTP when enabled); the endpoint consumes the grant, invalidates the old key at once, keeps sessions, ends open recoveries, audits `RecoveryKeyRegenerated`, queues the notification and returns the key once. Missing grant `403` `grant.required`, invalid `403` `grant.invalid`. | `Features/Accounts/RecoveryKey/RegenerateRecoveryKey/RegenerateRecoveryKeyTests.cs`; `regenerate-recovery-key-dialog.spec.ts`; e2e `accounts/recovery-key-regeneration.spec.ts` |
| AC14 | Account → Security shows the key creation date and whether saving was confirmed; an unconfirmed key shows a reminder and makes "Generate new key" the primary action. | `Features/Accounts/Security/GetAccountSecurityTests.cs`; `security-page.spec.ts`; e2e `accounts/recovery-key-regeneration.spec.ts` |
| AC15 | Valkey limits: start and resend `RecoveryRequests` (10 / 15 min per address); proof `RecoveryVerification` (10 / 15 min) plus 5 attempts per recovery; session endpoints `RecoverySession` (30 / 15 min); recovery TOTP confirmation `TotpVerification` plus 5 attempts per secret. Exhausted `429` with `Retry-After` and a localized countdown; Valkey down `503`; no lockout. | `.../RecoveryRateLimitTests.cs`; `Api/Infrastructure/RateLimiting/*` |
| AC16 | The "account recovered" and "recovery key regenerated" e-mails (en, pt-BR, es) carry the notice, the UTC time and a plain link to Account → Security only; no key, code, secret, token, IP or state-changing link. | `Features/Accounts/Notifications/SendSecurityNotificationEmail/*` |
| AC17 | The recovery e-mail, proof, support, new passkey, new TOTP, new key and done screens, the sign-in link, the Security recovery key section and the regeneration dialog exist in en, pt-BR and es, follow `.tailor/design.md` with existing tokens, pass axe WCAG 2.2 AA in light and dark at 390, 768, 1024 and 1440 px; the language selector keeps the current step (state is server-side), except on the new key screen, which has no selector because the key is shown once and exists only in memory (user decision, review round 1). | e2e `visual/recovery-screens.spec.ts`, `visual/account-screens.spec.ts`, `accounts/recovery-language.spec.ts` |
| AC18 | Audit entries `RecoveryCodeSent` (Worker), `RecoveryProofAccepted`, `AccountRecovered`, `RecoveryKeyRegenerated` (plus `SignedIn`, `RecoveryKeyAcknowledged`, `SensitiveOperationGranted`) record actor, action, time, subject and hashed client address in the same transaction; logs, traces and audit never hold e-mail, name, code, key, secret, QR, credential or cookie values. | `Features/Accounts/AuthenticationPrivacyTests.cs`; handler tests above |
| AC19 | Recovery always needs both proofs; neither alone opens a session. | `VerifyRecoveryProofTests.cs` (code-only and key-only fail) |
| AC20 | Enumeration safety by construction: every accepted start does the same work and queues one `SendRecoveryCodeEmailCommand`; the Worker alone decides whether to mint and send; response, headers and cookie are identical. | `StartRecoveryTests.cs`; `SendRecoveryCodeEmailTests.cs` |
| AC21 | The code is 6 random digits, valid 15 minutes, single use, stored as `SHA-256(recoveryId:code)`; both comparisons run in constant time and always run, also for unknown accounts; attempts are reserved atomically before comparing, at most 5; success clears the code hash. | `VerifyRecoveryProofTests.cs`; `RecoveryCodeTests.cs` |
| AC22 | `__Host-aspiready-recovery` (Data Protection purpose `Accounts.Recovery.State`, HttpOnly, Secure, SameSite=Strict, 15 minutes) carries only the recovery id, a state version and the expiry; the account comes from the server row; a tampered cookie or stale version answers `recovery.invalid`. | `RecoveryCookieIsolationTests.cs` |
| AC23 | Passkey creation options use the account's user entity with user verification and resident key required and an explicit `ServerDomain`; the challenge hash is consumed once atomically; a replayed or foreign-origin attestation, missing user verification, wrong user handle or a credential registered to any account answers `400` `recovery.passkeyFailed`. | `RegisterRecoveryPasskeyTests.cs` |
| AC24 | Every state-changing recovery and regeneration endpoint validates antiforgery; the token is reissued at session open (anonymous) and at completion (bound to the new session). | `VerifyRecoveryProofTests.cs`; `CompleteRecoveryTests.cs`; `Api/Infrastructure/AntiforgeryTests.cs` |
| AC25 | Completion and regeneration lock the account row; completion re-checks active (blocked answers `recovery.invalid`, nothing changes) and deletes every other recovery of the account; two concurrent completions produce exactly one winner. | `CompleteRecoveryTests.cs` |
| AC26 | Recovery and account responses are `no-store`; the new key is returned only by completion or regeneration; the code e-mail has the code, its validity and a "not you" line, no link; nothing sensitive reaches logs, traces, audit or exception messages. | `CompleteRecoveryTests.cs`; `RecoveryCodeEmailComposerTests.cs`; `AuthenticationPrivacyTests.cs` |
| AC27 | Code e-mails are limited per address (`RateLimiting:RecoveryEmail`, 3 / 1 h, HMAC of the normalized e-mail, counted on start and resend); beyond it the request still answers the same `202` and queues no e-mail. | `RecoveryRateLimitTests.cs`; `StartRecoveryTests.cs` |

## Threats and mitigations

| Threat (STRIDE) | Mitigation |
|---|---|
| Spoofing: account takeover through one stolen factor | Both the mailbox code and the recovery key are required; neither alone opens anything (AC19). |
| Spoofing: guessing the code or key | 5 attempts per recovery reserved atomically before comparing, per-address proof limit, 15-minute life, constant-time comparisons that always run (AC15, AC21). |
| Spoofing: recovery cookie used as a session | Own Data-Protected Strict cookie with a state version, accepted only by recovery endpoints (AC7, AC22). |
| Information disclosure: account enumeration | Same work, response, headers and cookie for every address; the Worker decides; timing differs only by queue delivery (AC2, AC20). |
| Information disclosure: code, key, secret or credential leaks | Hashes only at rest, protected pending TOTP secret, `no-store`, no link in the code e-mail, nothing in logs or audit (AC18, AC21, AC26). |
| Tampering: partial or concurrent completion | One transaction with the account row locked; pending credentials live only on the recovery row and are applied at completion; one winner among concurrent recoveries (AC8, AC10, AC25). |
| Tampering: CSRF | Antiforgery on every state change, reissued at session open and completion (AC24). |
| Elevation of privilege: blocked account recovers | Active re-check at proof and at completion (AC10, AC25). |
| Elevation of privilege: stale sessions survive | Completion ends every session, challenge and grant; regeneration ends open recoveries (AC10, AC13). |
| Repudiation | Audit entries in the same transaction with hashed client address (AC18). |
| Denial of service: mail flooding | Per-address hourly budget, per-client request limits, 503 when Valkey is down (AC15, AC27). |

### Residual risks

- Whoever holds both the mailbox and the recovery key can recover the account (recorded in `docs/deploy.md`).
- Anyone can spend an address's hourly code budget (3 / h) and delay that person's recovery.
- Platform authenticators may replace a local credential that has the same user handle when the new passkey
  is created, even if the recovery is then abandoned; the server state is unchanged.
- Send-then-commit: a lost commit after sending the e-mail can produce a duplicate e-mail on parallel
  redelivery, as with invitations.
- The silent per-address limit still lets an accepted resend clear the previous code, so the person waits
  for an e-mail that may not come until the budget refills.
- A stale tab that sends a request with an outdated state version ends the recovery cookie, and the person
  restarts.
- Restarting the recovery TOTP step resets that step's wrong-attempt counter.

## Modules

- **Core** `Features/Accounts/Recovery`: `AccountRecovery`, `AccountRecoveryConfiguration`, `AccountRecoveryRowLock`,
  `IRecoveryDeliveryLimiter`, `RecoveryDeliveryDecision`, `RecoveryStage`,
  `RecoveryCode`, `PendingRecoveryPasskey`, `RecoveryPendingTotpKey`, `RecoveryAccess`, and the operations
  `StartRecovery`, `GetRecovery`, `CancelRecovery`, `ResendRecoveryCode`,
  `SendRecoveryCodeEmail`, `VerifyRecoveryProof`, `IssueRecoveryPasskeyChallenge`, `GetRecoveryPasskeySubject`,
  `RegisterRecoveryPasskey`, `StartRecoveryTotp`, `ConfirmRecoveryTotp`, `CompleteRecovery`.
  `Features/Accounts/RecoveryKey` (`Normalize`, `RegenerateRecoveryKey`), `Features/Accounts/AccountRowLock`,
  `Features/Accounts/Totp` (`TotpAuthenticatorContent`, `VerifyPendingAsync`), `Features/Platform/Support`
  (options, validator), `Common/Security` (`InstallationSecretKey`, `EmailAddressHasher`), `Common/Time`
  (`StorableTime`, `GetStorableUtcNow`), `Common/Localization/AccountEmailLanguage`; notifications, purge,
  security summary, grants and audit extended; `Infrastructure/Identity/PendingAuthenticatorKeyScope`.
- **Api** `Features/Accounts/Recovery` (cookie, cookie state, delivery limit, one folder per endpoint),
  `Features/Accounts/RecoveryKey/RegenerateRecoveryKey`, `Features/Platform/Support/GetSupportContacts`,
  problem codes, rate-limit policies and the silent per-address limiter.
- **Worker**: `AddRecoveryCodeDelivery()` and the `recovery-code-email` listener; purge of recoveries.
- **Web**: `features/accounts/recovery` (service, routes, stage guard, e-mail, proof, support, passkey, TOTP,
  key and done pages), `features/accounts/security` (recovery key section, regeneration dialog, grant steps,
  expired-grant handling, shared dialog config), `shared/recovery-key`, `shared/totp-enrollment`,
  `shared/support-contacts`, `shared/countdown`, `core/http/antiforgery-token`.
- **e2e**: recovery, TOTP, support, language and key regeneration specs, the recovery flow helper and the
  recovery visual sweep.

## Data changes

Platform database, additive only. Migration `20261205024227_AccountRecovery` adds the `AccountRecoveries`
table: `Id`, nullable `AccountId` (cascade), `EmailHash`, `Stage` (`ProofPending` or `SessionOpen`),
`StateVersion`, `CodeHash`, `CodeRequestedAt`, `CodeIssuedAt`, `FailedAttempts`, `TotpRequired`,
`PasskeyChallengeHash`, `PendingPasskey` (jsonb), `PendingTotpKey` (protected), `TotpFailedAttempts`,
`TotpConfirmedAt`, `CreatedAt` and an indexed `ExpiresAt`. The recovery key fields on the account
(`RecoveryKeyHash`, `RecoveryKeyCreatedAt`, `RecoveryKeyAcknowledgedAt`) already existed; completion and
regeneration rewrite them and clear the acknowledgment.

## API, configuration and i18n

| Method and path | Purpose | Rate limit |
|---|---|---|
| `POST /api/auth/recovery` | Start (always `202`) | `RecoveryRequests`; silent `RecoveryEmail` |
| `GET` / `DELETE /api/auth/recovery` | State / cancel | `RecoverySession` |
| `POST /api/auth/recovery/code` | Resend a code | `RecoveryRequests`; silent `RecoveryEmail` |
| `POST /api/auth/recovery/proof` | Code plus key | `RecoveryVerification` |
| `POST /api/auth/recovery/passkey-creation-options`, `/passkey` | New passkey | `RecoverySession` |
| `POST /api/auth/recovery/totp`, `/totp/confirmation` | New TOTP secret | `RecoverySession`; `TotpVerification` |
| `POST /api/auth/recovery/completion` | Complete, return new key once | `RecoverySession` |
| `GET /api/support` | Support contacts for a language | none |
| `POST /api/account/recovery-key` | Regenerate (grant `recoveryKey.regenerate`) | grant ceremony `Grants` |
| `GET /api/account/security` | Adds key creation date and acknowledgment | unchanged |

- **Configuration**: `Support__Email`, `Support__Url`, `Support__Message__{en,pt-BR,es}` (AppHost parameters
  `support-email` and `support-url`; messages through a Compose override);
  `RateLimiting__RecoveryRequests`, `RecoveryEmail`, `RecoveryVerification`, `RecoverySession`
  (`PermitLimit`, `Window`). Documented in `docs/deploy.md`.
- **Problem codes**: `recovery.invalid`, `recovery.email.format`, `recovery.resendTooSoon`,
  `recovery.proofInvalid`, `recovery.attemptsExhausted`, `recovery.code.format`, `recovery.key.format`,
  `recovery.passkeyFailed`, `recovery.totpNotRequired`, `recovery.incomplete`.
- **Notification kinds**: `AccountRecovered`, `RecoveryKeyRegenerated`; the code e-mail has its own composer.
- **i18n**: about 130 new units per locale in `messages.xlf`, `messages.pt-BR.xlf` and `messages.es.xlf`,
  plus the recovery e-mail resources in three languages.

## Decisions during execution and review

- **AC17 exception**: the new key screen has no language selector; the key exists only in memory and is shown
  once, so switching locale would lose it (user decision, review round 1).
- **`GetStorableUtcNow`**: PostgreSQL stores microseconds, so timestamps compared after a database round trip
  are truncated to microseconds first (`StorableTime.Truncate`). Every recovery handler and its tests use it.
- **`excludeCredentials` stripped** (spike S1): Identity lists the account's passkeys in the creation options,
  which would stop a person holding an old passkey on the same authenticator from creating the new one, so
  `IssueRecoveryPasskeyChallenge` removes the exclude list from the options JSON. The attestation still
  rejects a credential id registered to any account.
- **`PendingAuthenticatorKeyScope` lease** (spike S2): a static `AsyncLocal` lease that
  `PlatformUserStore.GetAuthenticatorKeyAsync` consults, so Identity's own TOTP provider verifies a code
  against the pending secret without writing it to the account; no own TOTP math. A static is used because a
  scoped instance can be built twice by Wolverine code generation.
- **`AccountRowLock`** (spike S3): `SELECT 1 FROM "AspNetUsers" … FOR UPDATE` inside the open transaction
  serializes completion and regeneration per account; completion uses store-level calls and
  `ExecuteDeleteAsync`, never two `UserManager` updates.
- **Regeneration ends in-flight recoveries**: a new key must not leave an open recovery that proved the old
  one, so regeneration deletes every recovery of the account.
- **An accepted resend invalidates the previous code immediately**: the resend clears `CodeHash` and the Worker
  mints a new code; stale queued messages are dropped by the requested-at match.
- Pending credentials live only on the recovery row; the Worker purge removes abandoned ones.
