# Bootstrap and installer invitation with passkey account

Delivered 2026-12-02 · `tailor-add-feature` · changed 2026-12-17 · `tailor-change-feature` · project exemplar ([.tailor/exemplar.md](../exemplar.md))

## Problem

A fresh installation has empty databases and no one who can administer it. Someone has to become the first
platform administrator without a default password, a seeded account or a manual database edit.

## Solution

A one-shot `bootstrap` command in the Worker creates and migrates the platform database and the initial
organization database, creates the initial organization in `NeedsConfiguration` and sends one installer
invitation to `Bootstrap:InstallerEmail`. The invited person opens the link, types their name, registers a
passkey, saves the recovery key shown once and ends up signed in as platform administrator and
administrator of the initial organization.

## Flow

1. Local startup (AppHost parameter `installer-email`) and deployment (Compose service `bootstrap`, gated by
   `service_completed_successfully`) run bootstrap before the Api and the Worker start.
2. Bootstrap writes the organization, the installer invitation (24 h, `Invitations:InstallerValidity`) and
   the audit entry, and queues `SendInvitationEmailCommand` through the outbox. Running it again changes
   nothing while the invitation is pending and valid; an expired invitation is marked expired and a new one
   is sent; once a platform administrator exists it never invites again.
3. The Worker mints the random token when it sends the e-mail, stores only its SHA-256 hash and sends the
   link `/{locale}/invitation#token=…` in the localization mode's language (MailKit; Mailpit locally).
4. The page reads the token from the fragment, removes it from the address and exchanges it by POST for a
   short invitation cookie. Invalid, used and unknown links share one generic screen; expired, rate-limited
   and unavailable have their own.
5. Name step (1–100 characters after trimming) → passkey step (discoverable, user verification required,
   any authenticator) → acceptance creates everything in one transaction and signs the person in.
6. Recovery key step: shown once with Copy and an "I saved my recovery key" checkbox; Continue stores the
   acknowledgment time and an audit entry. The account-created screen confirms the result.

## Acceptance criteria

| AC | Given / When / Then |
|---|---|
| AC1 | Given empty databases and a valid `Bootstrap:InstallerEmail`, when bootstrap runs, then the platform database and the initial organization database exist and are migrated, the initial organization is `NeedsConfiguration`, one installer invitation (platform administrator + initial organization administrator) is stored with a 24 h expiry, its e-mail is queued through the outbox, and the Api starts only after bootstrap succeeded. |
| AC2 | Given no active platform administrator and an empty or invalid installer e-mail, when bootstrap runs, then it exits non-zero with a diagnostic naming the setting `Bootstrap__InstallerEmail` (never the value), and the Api is not released. |
| AC3 | Given bootstrap already ran (or two runs start at once), or two `SendInvitationEmailCommand` deliveries for the same invitation run concurrently (installer, organization, or member), when delivery runs, then execution is serialized per `InvitationId` via a PostgreSQL transaction-scoped advisory lock (`pg_advisory_xact_lock`) inside the active transaction, at most one e-mail and one `InvitationSent` audit entry are produced, the single delivered token matches the persisted `TokenHash`, and no duplicate organization, database, invitation or e-mail is created. |
| AC3b | Given a valid pending installer invitation whose `SentAt` is still `null`, re-running bootstrap still recovers delivery; given a concurrent row update (e.g., language change) during delivery, optimistic concurrency retry continues to succeed without deadlock; given concurrent deliveries for distinct invitations, they run in parallel without blocking each other; calling `AcquireForTransactionAsync` without an active transaction fails closed. |
| AC4 | Given SMTP or the broker is unavailable, when the invitation e-mail is due, then delivery is retried durably until it succeeds and the invitation stays valid; a permanent SMTP rejection moves the message to the dead-letter store without logging the address. |
| AC5 | Given an active platform administrator exists, when bootstrap runs, then `Bootstrap:InstallerEmail` is ignored and no installer invitation is created; installer acceptance requests are rejected with the generic invalid response. |
| AC6 | Given localization mode `single`, the e-mail uses `Localization:Language`; in `multi`, it uses `Bootstrap:InstallerLanguage` (`en`, `pt-BR`, `es`) or `en`; the link opens `/{locale}/invitation#token=…` in that language. |
| AC7 | Given an installer invitation older than its validity (24 h, `Invitations:InstallerValidity`), when the link is opened, then the localized expired state is shown; when bootstrap runs again, the expired invitation is marked expired and a new one is sent to the same e-mail; never two valid installer invitations. |
| AC8 | Given an unknown, malformed, revoked or used token, when it is exchanged, then the same generic invalid response and screen are shown (constant-time hash compare); repeated attempts beyond the policy return 429 with code `rateLimit.exceeded` and `Retry-After`. |
| AC9 | Given a valid invitation, a valid name and a successful passkey ceremony, when the account is created, then the account (e-mail from the invitation, confirmed; language from the page locale), the passkey, the platform administrator grant and the initial organization administrator membership are stored, the invitation is consumed, and a session cookie is issued. |
| AC10 | Given the passkey ceremony is cancelled or fails (client or attestation), then nothing is written, the invitation stays valid, and a localized explanation with retry is shown. |
| AC11 | Given a name that is empty, whitespace or longer than 100 characters after trimming, then the Api returns ProblemDetails 400 with field `name` and code `account.name.required` or `account.name.tooLong`, shown localized next to the field. |
| AC12 | Given two concurrent acceptance submissions for one invitation, then exactly one account exists and the other request gets the generic invalid response. |
| AC13 | Given the account was created, then the recovery key is shown once (JetBrains Mono, groups of 4), with a Copy button only; the "I saved my recovery key" checkbox enables Continue; Continue persists `RecoveryKeyAcknowledgedAt` and an audit entry; only the key hash is stored. |
| AC14 | The four screens exist in `en`, `pt-BR` and `es`, follow `.tailor/design.md` (signed-out account panel), pass axe WCAG 2.2 AA in light and dark at 390, 768, 1024 and 1440 px, and in `multi` mode the language selector switches locale keeping the current step and persists the preference. |
| AC15 | Audit entries (bootstrap completed, invitation prepared, invitation sent, invitation accepted, recovery key acknowledged) record actor, action, time and hashed IP in the same transaction as the change; logs contain no personal data. |
| AC16 | Passkey registration requires user verification and resident key; `ServerDomain` is set explicitly per environment; an attestation without UV is rejected. |
| AC17 | E-mail and roles come only from the server-side invitation; any client-supplied e-mail or role is ignored and never bound. |
| AC18 | Every state-changing JSON endpoint validates antiforgery (cookie + `X-XSRF-TOKEN` header); a missing or wrong token returns 400 `antiforgery.invalid`. |
| AC19 | The token travels in the URL fragment, is exchanged by POST, and the URL is cleaned immediately; invitation pages send `Referrer-Policy: no-referrer`; invitation and account API responses send `Cache-Control: no-store`; no token, key or e-mail appears in logs or traces. |
| AC20 | Invitation endpoints are rate limited per trusted client IP with Valkey atomic counters; when Valkey is unreachable they return 503 `rateLimit.unavailable`. |

## Threats and mitigations

| Threat (STRIDE) | Mitigation |
|---|---|
| Spoofing: guessed or replayed invitation link | 256-bit random single-use token, valid 24 h, stored as hash only, constant-time compare, generic invalid response, rate limit per trusted IP (AC8, AC20). Residual risk: whoever reads the installer mailbox holds the invitation (documented in `docs/deploy.md`). |
| Spoofing: weak authenticator | Passkey with user verification and resident key; `ServerDomain` explicit per environment (AC16). |
| Tampering: client chooses e-mail or roles | E-mail and roles come only from the server-side invitation (AC17); antiforgery cookie plus header on every state-changing endpoint (AC18). |
| Repudiation | Audit entries for bootstrap, preparation, sending, acceptance and acknowledgment, in the same transaction as the change, with a client address only as an HMAC hash (AC15). |
| Information disclosure | Token in the URL fragment, POST exchange, URL cleaned, `Referrer-Policy: no-referrer`, `Cache-Control: no-store`; no token, recovery key or e-mail in logs, traces or exceptions (AC19). |
| Denial of service | Valkey atomic counters per trusted IP; 503 `rateLimit.unavailable` when Valkey is down (AC20). |
| Elevation of privilege | Installer acceptance rejected once a platform administrator exists (AC5); concurrent acceptances produce exactly one account (AC12). |
| Tampering / Availability: duplicate or orphaned invitation token under concurrent delivery | `SendInvitationEmailHandler.LoadAsync` acquires a PostgreSQL transaction-scoped advisory lock (`pg_advisory_xact_lock`) keyed by domain-scoped `InvitationId` inside Wolverine's active EF Core transaction before reading `Invitations`; PostgreSQL releases the lock atomically on `COMMIT`/`ROLLBACK` (zero leak on crash), and `AcquireForTransactionAsync` fails closed without an active transaction (AC3, AC3b). |

## Modules

- **Core**: `Features/Platform/Bootstrap` (runner, installation secret, platform administrator),
  `Features/Invitations` (Installer preparation, Delivery e-mail, Acceptance exchange, current and accept),
  `Features/Accounts` (account, recovery key acknowledgment), `Features/Organizations` (organization,
  membership), `Features/Audit`, `Common` (e-mail templates, localization, token hashing, site URLs) and
  `Infrastructure` (persistence, tenancy, messaging, Identity, health).
- **Api**: seven endpoints under `/api` (antiforgery token, localization, invitation exchange, current
  invitation, passkey creation options, acceptance, recovery key acknowledgment), rate-limit policies,
  ProblemDetails with stable codes, `__Host-` session and passkey-state cookies.
- **Worker**: the `bootstrap` command and the SMTP sender with failure classification.
- **AppHost and delivery**: `installer-email` and `installer-language` parameters, the bootstrap resource,
  healthchecks, local Mailpit; e2e stack in `.github/e2e` and the CI e2e job.
- **Web**: `features/invitations/acceptance` (entry, link states, name, passkey, recovery key, account
  created), `core/http`, `core/language`, `shared/account-panel`, `shared/step-progress`; 59 messages in
  en, pt-BR and es.

## Data changes

- **Platform database** (migration `Initial`): Identity user context tables with passkeys (`AspNetUsers`
  carries name, confirmed e-mail, language, recovery key hash, creation and acknowledgment times),
  `Organizations` (one flagged initial), `DatabaseLocations`, `Memberships`, `PlatformAdministrators`,
  `Invitations` (kind, e-mail, state, language, expiry, sent and accepted times, token hash, concurrency
  token; a filtered unique index allows one pending installer invitation), `AuditEntries`,
  `InstallationSecrets` and `DataProtectionKeys` (ADR 0022). Wolverine creates its own inbox and outbox
  tables in each database.
- **Organization database** (migration `Initial`): empty baseline of the common model lineage.

## Verification

| Criterion | Status | Evidence |
|---|---|---|
| AC3 | Verified | `src/Aspiready.Core/Infrastructure/Tenancy/AdvisoryLock.cs` (`KeyFor(long, Guid)`, `AcquireForTransactionAsync`), `src/Aspiready.Core/Features/Invitations/Delivery/SendInvitationEmail/SendInvitationEmailHandler.cs` (`LoadAsync`), `SendInvitationEmailHandlerTests.ConcurrentDeliveriesForTheSameInvitationSendExactlyOneEmail`, `SendInvitationEmailHandlerTests.DuplicatePublishedCommandsForTheSameInvitationSendExactlyOneEmail`, `BootstrapRunnerTests.ConcurrentRunsCreateOneOrganizationOneDatabaseOneInvitationAndOneEmail`. |
| AC3b | Verified | `AdvisoryLockTests` (`KeyForWithScopeIsDeterministicAndSeparatesScopesAndIdentifiers`, `AcquireForTransactionWithoutActiveTransactionThrowsInvalidOperationException`), `SendInvitationEmailHandlerTests.ConcurrentDeliveriesForDifferentInvitationsRunInParallel`, `SendInvitationEmailHandlerTests.AConcurrentChangeToTheInvitationIsRetriedOnceWithFreshData`, `PrepareInstallerInvitationHandlerTests.ValidPendingInvitationThatWasNeverSentIsSentOnTheNextRun`. |
