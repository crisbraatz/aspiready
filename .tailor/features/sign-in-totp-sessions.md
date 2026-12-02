# Sign-in with passkey, TOTP and device sessions

Delivered 2026-12-02 · `tailor-add-feature`

## Problem

After the installer account exists there is no way to come back: no sign-in, no second factor and no
control over where the account is signed in. Sensitive changes also need a fresh proof of presence, not
just an open session.

## Solution

Passwordless sign-in with a discoverable passkey, an optional TOTP second factor required on every sign-in
when enabled, server-side device sessions the person can list and end, and a reusable single-use grant for
sensitive operations, first used to turn TOTP on and off. Account → Security is the signed-in destination
until the app shell exists.

## Flow

1. `/{locale}/sign-in` shows one "Sign in with passkey" button (options prefetched). The browser lists the
   site's passkeys; the person confirms with user verification.
2. The server consumes the single-use challenge, checks the account (active, confirmed e-mail, user
   verification) and stores the updated passkey. Without TOTP it starts a device session; with TOTP it
   issues a 5-minute partial sign-in state (Strict cookie plus a row) and the code page opens.
3. The code page accepts a 6-digit code: 5 wrong codes, or an expired state, return to the passkey step.
   A correct code starts the device session.
4. A device session is a row in the platform database; the cookie holds a 256-bit random value whose hash is
   stored. Every request checks it (idle 8 h, absolute 24 h, account active). The person lands on the return
   URL (local only) or Account → Security.
5. Account → Security shows two-step verification and the devices list (browser and system, signed in, last
   used, "This device"), with End, End other sessions and Sign out.
6. Turning TOTP on: a ceremony (fresh passkey) creates a 5-minute single-use grant → the server returns the
   QR (SVG data URI), the key in groups of 4 and the account → a correct code turns TOTP on, consumes the
   grant, records the audit entry and queues a localized notification e-mail.
7. Turning TOTP off: a ceremony with passkey and code → the grant is consumed, the key removed, sessions
   kept, audit entry and notification e-mail.
8. The Worker purges expired sessions, partial sign-in states, grants, passkey challenges and abandoned
   pending TOTP keys every 15 minutes.

## Acceptance criteria

| AC | Given / When / Then |
|---|---|
| AC1 | Given an active account without TOTP and its discoverable passkey, when the person presses "Sign in with passkey" on `/{locale}/sign-in` and the ceremony succeeds with user verification, then a new device session is recorded, the session cookie is set, the antiforgery token is reissued and the browser lands on the return URL or Account → Security. |
| AC2 | Given an account with TOTP enabled, when the passkey assertion succeeds, then no session is created; a partial sign-in state is issued and the TOTP page opens; a correct 6-digit code then creates the session and lands as in AC1. |
| AC3 | Given a partial sign-in state, when a wrong code is sent, then the response is 400 `totp.codeInvalid` with `attemptsRemaining`, the page shows the remaining attempts; the 5th wrong code discards the state and the page returns to the passkey step with a localized message; a state older than 5 minutes answers 400 `signIn.challengeInvalid`. |
| AC4 | Given a code was accepted (sign-in, grant step or enrollment confirmation), when the same code is sent again for the same account within its validity window, then it is rejected as `totp.codeInvalid` (and counts as a wrong attempt where attempts are counted). |
| AC5 | Given the passkey ceremony is cancelled, times out or fails in the browser, then nothing is sent or written and the sign-in page shows a localized retry message; the button works again. |
| AC6 | Given an unknown passkey, an assertion without user verification, an invalid or replayed assertion, or a blocked account, when the assertion is sent, then the response is the same 400 `signIn.failed` (same body, no session, no partial state) and the page shows the same generic message. |
| AC7 | Sign-in options, assertion and challenge reads are limited per trusted IP (`RateLimiting:SignIn`, default 30 / 15 min); TOTP code checks (sign-in, grant code step, enrollment confirmation) are limited per account and per IP (`RateLimiting:TotpVerification`, 10 / 15 min each); grant ceremonies per account and IP (`RateLimiting:Grants`, 20 / 15 min). Exhausted → 429 `rateLimit.exceeded` with `Retry-After`, shown as a localized countdown; Valkey down → 503 `rateLimit.unavailable`. No account lockout. |
| AC8 | Given no valid session, when a protected route (`/{locale}/account/security`) opens or an `/api/account` call returns 401, then the browser goes to `/{locale}/sign-in?returnUrl=<local path>` and after sign-in returns there. |
| AC9 | Sessions expire after `Sessions:IdleTimeout` (default 8 h, sliding) without use or `Sessions:AbsoluteLifetime` (default 24 h) after creation, whichever comes first; both are configurable per environment and validated at startup (idle > 0, absolute ≥ idle). |
| AC10 | Given a session was ended (elsewhere, by end-others or sign-out) or the account became blocked, when the next request arrives, then it gets 401 `authentication.required`; every request validates the session against the database without a cache. |
| AC11 | Account → Security lists the account's active sessions: browser and operating system derived from the User-Agent at creation, created time, last used time, "This device" on the current one; no IP or location; at most 100, current first then most recently used. |
| AC12 | "End" on another session ends it (204) and it disappears from the list; "End other sessions" ends every session of the account except the current one; neither needs a grant. |
| AC13 | "Sign out" ends the current session, clears the cookie, reissues an anonymous antiforgery token and opens the sign-in page; the old cookie no longer authenticates. |
| AC14 | A sensitive operation needs a grant from a fresh ceremony (passkey with user verification restricted to the account's passkeys, plus TOTP when enabled): single use, valid 5 minutes, bound to account, action, resource and organization (null for now). A missing grant id → 403 `grant.required`; expired, consumed, failed, other account's, other action or resource → 403 `grant.invalid`; two concurrent consumers → exactly one wins. |
| AC15 | TOTP enable: grant (`totp.enable`) → server generates the secret → QR (server SVG via data URI `<img>`), manual key in groups of 4 (JetBrains Mono) and issuer are shown → a correct code enables TOTP, consumes the grant, writes the audit entry and queues the localized notification e-mail; a wrong code keeps the enrollment pending; when the grant expires the pending secret is discarded. |
| AC16 | TOTP disable: grant (`totp.disable`, passkey + code) → the key is removed, TOTP is off, all sessions are kept, audit entry and localized notification e-mail; the next sign-in needs no code. |
| AC17 | Accepting the installer invitation records a device session like any sign-in (listed as "This device"); the account-created page has "Go to Security", which opens Account → Security without signing in again. |
| AC18 | The sign-in, TOTP code, Account → Security (with both dialogs) and account-created screens exist in `en`, `pt-BR` and `es`, follow `.tailor/design.md`, pass axe WCAG 2.2 AA in light and dark at 390, 768, 1024 and 1440 px; in `multi` mode the language selector switches locale keeping the current step (the TOTP step survives through the partial state). |
| AC19 | Audit entries `SignedIn`, `SignedOut`, `SessionEnded`, `OtherSessionsEnded`, `SensitiveOperationGranted`, `TotpEnabled`, `TotpDisabled` record actor, action, time, subject id and hashed client address in the same transaction as the change; logs, traces and audit contain no e-mail, name, code, secret, QR, token or cookie value. |
| AC20 | The session cookie `__Host-aspiready-session` carries a 256-bit random value (HttpOnly, Secure, SameSite=Strict, Path=/, Max-Age = absolute lifetime); only its SHA-256 hash is stored; every sign-in (and the acceptance) issues a new value and ends the session the request carried, if any. |
| AC21 | The partial sign-in state lives in `__Host-aspiready-sign-in` (Data Protection purpose `Accounts.SignIn.Challenge`, HttpOnly, Secure, SameSite=Strict, Max-Age 5 min) backed by a server row with the attempt counter; it is accepted only by the challenge endpoints, never authenticates any other endpoint, and is deleted on success, cancel, exhaustion or expiry. |
| AC22 | Passkey assertion options and state are single use, short lived and origin- and RP-bound (`ServerDomain` explicit); user verification is required; a replayed assertion or one for another origin fails as `signIn.failed` (or `grant.ceremonyFailed` in a ceremony). |
| AC23 | The TOTP secret is stored encrypted with Data Protection (purpose `Accounts.Totp.AuthenticatorKey`); the raw database value never equals or contains the secret; it is returned only by the enrollment start response (`Cache-Control: no-store`) and never in logs, e-mails or audit. Residual risk: the key ring lives in the platform database (ADR 0022), so a copy of that database alone reveals secrets. |
| AC24 | Session ids in the API are opaque public ids (UUID v7), never the cookie value or hash; ending another account's session id, or an unknown id, answers 404 `session.notFound` and changes nothing. |
| AC25 | The `returnUrl` is accepted only when it is a local path (starts with a single `/`, no scheme, no `//` or `/\`, no control characters); anything else falls back to Account → Security. |
| AC26 | Every state-changing endpoint of this feature validates antiforgery (400 `antiforgery.invalid`); the token is reissued after sign-in (bound to the new identity), after the TOTP step and after sign-out (anonymous). |
| AC27 | The Worker purges expired sessions (idle or absolute), expired partial sign-in states, expired or finished grants, expired TOTP code uses and pending TOTP keys without a live `totp.enable` grant, every `Maintenance:PurgeInterval` (default 15 min). |
| AC28 | The TOTP enabled/disabled e-mails contain the account's localized notice, the time (UTC) and a plain link to Account → Security only; no secret, code, QR, token, IP or link that changes state. |

## Threats and mitigations

| Threat (STRIDE) | Mitigation |
|---|---|
| Spoofing: stolen or fixed session cookie | 256-bit random value, hash only stored, `__Host-` Secure HttpOnly SameSite=Strict, new value on every sign-in, server-side end and expiry (AC20, AC9, AC10). |
| Spoofing: partial sign-in used as a session | Own Data-Protected Strict 5-minute cookie bound to a row, accepted only by the code endpoints (AC21). |
| Spoofing: replayed or phished assertion | Server-side single-use challenge consumed atomically (works with sign count 0), origin and `ServerDomain` checked, user verification required (AC22). |
| Information disclosure: TOTP secret | Encrypted at rest with its own Data Protection purpose, returned only by the enrollment start with `no-store`, never in logs, e-mails or audit (AC23). Residual risk: a copy of the platform database alone decrypts it (key ring in the same database). |
| Information disclosure / elevation: ending another account's session | Opaque public ids; another account's id answers the same 404 as an unknown id (AC24). |
| Tampering: open redirect | Return URL limited to local paths with a single leading `/` (AC25). |
| Tampering: CSRF | Antiforgery on every state change, reissued after sign-in and sign-out (AC26). |
| Elevation of privilege: reused or diverted grant | Single use, 5 minutes, bound to account, action, resource and organization; atomic consumption (AC14). |
| Repudiation | Audit entries in the same transaction with hashed client address (AC19). |
| Denial of service | Valkey limits per client address and account, 503 when Valkey is down (AC7); Worker purge (AC27). |
| Information disclosure: notification e-mail | No secret and no state-changing link, only what changed, when, and a Security link (AC28). |

## Modules

- **Core** `Features/Accounts`: `SignIn` (options, passkey sign-in, challenge, code), `Sessions` (options,
  token, starter, authenticator, ender, list, end, end others, sign-out, user-agent description), `Grants`
  (begin, passkey, code, consumer, sensitive operations), `Totp` (verifier with replay claim, key format, QR,
  enrollment start and confirmation, disable), `Passkeys` (single-use challenges), `Security` (summary),
  `Notifications` (security notification e-mail in en, pt-BR and es), `Maintenance` (purge);
  `Infrastructure/Identity` (`PlatformUserStore` protects the authenticator key).
- **Api**: `Infrastructure/Sessions` (custom `Session` authentication scheme, cookie, sign-in completion),
  `Infrastructure/PasskeyAssertion`, rate-limit partitions per client address and account, 16 new endpoints
  under `/api/auth` and `/api/account`, problem codes for sign-in, TOTP, grants, sessions and authorization.
- **Worker**: authentication state purge service (`Maintenance:PurgeInterval`) and the notification e-mail
  listener.
- **Web**: `features/accounts/sign-in` (sign-in and code pages), `features/accounts/security` (Security page,
  enable and disable dialogs, grant ceremony), `core/auth` (return URL, signed-in guard, 401 redirect),
  `shared/passkeys`, `shared/totp-code`, `shared/rate-limit-notice`; "Go to Security" on the account-created
  page.
- **e2e**: sign-in, TOTP, Security, sessions and dialog motion specs plus the account visual sweep.

## Data changes

Platform database, additive only:

- Migration `SignInTotpSessions`: `DeviceSessions`, `SignInChallenges`, `SensitiveOperationGrants`,
  `TotpCodeUses`; `AccountStatus.Blocked` value (set later by platform administration).
- Migration `PasskeyChallenges`: `PasskeyChallenges` (single-use sign-in and grant challenges).
- TOTP keys are stored encrypted in the existing Identity token table.
