# Platform administration: accounts, platform administrators and organization suspension

Delivered 2026-12-09 · `tailor-add-feature`

## Problem

Platform administrators could create organizations and manage the responsible invitation, but they could not see who
has an account, cut off a person who must no longer reach the installation, hand the platform role to a colleague or
take it back, stop an organization without deleting it, or look inside an organization to see who belongs to it. A
suspended organization existed only as a status that nothing set.

## Solution

Under Account → Security → Platform, two pages: Organizations and Accounts. Accounts lists every account with a
search and a status filter, and opens a detail with status, created date, last access, active session count, the
Platform administrator chip, the organizations the person belongs to and an Access section. From there a platform
administrator blocks or unblocks the account (confirmation) and makes or removes a platform administrator (fresh
passkey, plus the authenticator code when enabled). A block ends every session at once and prevents sign-in and
recovery without revealing it; memberships stay. Organizations gains a detail page (logo, status, created date,
database name with Copy, responsible invitation state, a read-only paged Members section and Pending invitations)
and Suspend / Reactivate with confirmation. A suspended organization answers as not found to every member,
administrators included, and its pending invitations stop working until reactivation. The affected people are
e-mailed, every change is audited and versioned, and the last active platform administrator is protected.

## Flow

1. Security shows a "Platform" section only to platform administrators, with Organizations and Accounts links. The four
   platform pages share a header (Platform admin badge, Back to Security, an Organizations / Accounts navigation) and
   live at `/platform/organizations`, `/platform/organizations/:organizationId`, `/platform/accounts` and
   `/platform/accounts/:accountId`. Anyone else sees the forbidden state and no links.
2. Accounts (`/platform/accounts`): 20 per page ordered by name, each row with avatar, name, e-mail, status chip,
   created date and last access ("Never" when none). One search field (name or e-mail, contains, case-insensitive, at
   most 100 characters, debounced) and an All / Active / Blocked filter; both and the page live in the query string.
   An empty result offers Clear filters.
3. Account detail: facts (status, created, last access, active sessions), the Platform administrator chip and the
   paged organizations with role, membership status and organization status chips, each linking to the organization
   detail. The Access section holds Block / Unblock and Make / Remove platform administrator; on the own account both
   are disabled with a visible reason.
4. Block asks for confirmation, deletes the person's sessions, sign-in challenges, recoveries and unused grants, sets
   Blocked and e-mails them. Their next request is unauthenticated; passkey sign-in and recovery answer exactly like an
   unknown account. Unblock sets Active, ends any session still present and e-mails them; nothing old is revived and
   memberships return with the same roles.
5. Make / Remove platform administrator is a two-step dialog: the passkey ceremony for that target account, then the
   actor's code when TOTP is on. The grant is bound to the action and the target and consumed once. The new
   administrator reaches platform routes on their next request; a revoked one gets `403` on theirs.
6. Organization detail: logo or initials, name ("Not named yet" when null), status chip, created date, database name
   with Copy, responsible invitation state (accepted, pending with e-mail, expired, cancelled, none), Members (active and
   blocked, 20 per page, each linking to the account detail), Pending invitations (e-mail, role, expiry, Expired chip,
   20 per page) and a Status section. No member action exists on this page.
7. Suspend (Active organizations only) and Reactivate (Suspended only) ask for confirmation and carry `If-Match`.
   Suspension takes effect on the next request: members get the organization-not-found refusal on every route, the
   organization leaves My organizations and the Security link, open screens return to My organizations with a notice,
   and member invitations answer the generic invalid-link result. Reactivation restores everything, including
   unexpired invitations. Organization administrators are e-mailed on both.
8. A stale version answers `412` and the page reloads with a notice; a status that does not fit is a `409` for
   organizations and a `412` for accounts.

## Acceptance criteria

Test paths are relative to `tests/Aspiready.Tests/` (backend), `src/web/src/app/` (component) and `src/web/e2e/`
(e2e). An AC marked "backend only", "backend and component" or "e2e only" has no tests on the other sides.

| AC | Given / When / Then | Proved by |
|---|---|---|
| AC1 | Platform → Accounts lists avatar, name, e-mail, status chip, created date and last access ("Never" when none), ordered by name, 20 per page, searched by name or e-mail (contains, case-insensitive), filtered All / Active / Blocked, with an empty state. | `Features/Platform/Accounts/ListPlatformAccounts/ListPlatformAccountsTests.cs`; `Infrastructure/Persistence/PlatformAdministrationMigrationTests.cs`; `Features/Accounts/Sessions/SessionAuthenticatorTests.cs`; `Features/Accounts/SignIn/SignInWithPasskeyTests.cs`; `features/platform/accounts/platform-accounts-page/platform-accounts-page.spec.ts`; `features/platform/accounts/platform-accounts.spec.ts`; `shared/member-row/member-row.spec.ts`; e2e `platform/platform-accounts.spec.ts` |
| AC2 | The detail shows name, e-mail, status, created, last access, the Platform administrator chip, the active session count and the organizations with role, membership status and organization status, linking to the organization detail. | `Features/Platform/Accounts/GetPlatformAccount/GetPlatformAccountTests.cs`; `Features/Platform/Accounts/ListPlatformAccountOrganizations/ListPlatformAccountOrganizationsTests.cs`; `features/platform/accounts/platform-account-detail-page/platform-account-detail-page.spec.ts`; e2e `platform/platform-accounts.spec.ts` |
| AC3 | A non-platform-administrator gets `403` on every platform endpoint and the web never shows the links. | `Features/Platform/PlatformAccessTests.cs`; the `403` case of every platform endpoint test class and `PlatformAccountChangeContract.cs`; `features/accounts/security/security-page/security-page.spec.ts`; the platform page specs (forbidden state); e2e `platform/platform-accounts.spec.ts` |
| AC4 | Block (with confirmation) sets Blocked and deletes every session at once; the person can neither sign in nor recover, and the refusal does not reveal it; they are e-mailed; audited. | `Features/Platform/Accounts/BlockAccount/BlockAccountTests.cs`; `Features/Platform/Accounts/SignInBlockRaceTests.cs`; `Features/Accounts/SignIn/SignInWithPasskeyTests.cs`; `Features/Accounts/Recovery/StartRecovery/StartRecoveryTests.cs`; `Features/Accounts/Recovery/SendRecoveryCodeEmail/SendRecoveryCodeEmailTests.cs`; `SendAccountAdministrationNotificationEmailHandlerTests.cs`; `features/platform/accounts/account-access-dialogs.spec.ts`; e2e `platform/account-blocking.spec.ts` |
| AC5 | Unblock sets Active, the person can sign in again with no old session revived, is e-mailed; audited. | `Features/Platform/Accounts/UnblockAccount/UnblockAccountTests.cs`; `account-access-dialogs.spec.ts`; e2e `platform/account-blocking.spec.ts` |
| AC6 | Block leaves memberships unchanged; after unblock the person returns with the same roles. | `BlockAccountTests.cs`; `UnblockAccountTests.cs`; `ListPlatformAccountOrganizationsTests.cs`; `platform-account-detail-page.spec.ts`; e2e `platform/account-blocking.spec.ts` |
| AC7 | No self-block and no self-removal of the platform administrator role: buttons disabled with the reason, the Api answers `409` `account.self`. | `BlockAccountTests.cs`; `UnblockAccountTests.cs`; `Features/Platform/Accounts/GrantPlatformAdministrator/GrantPlatformAdministratorTests.cs`; `Features/Platform/Accounts/RevokePlatformAdministrator/RevokePlatformAdministratorTests.cs`; `platform-account-detail-page.spec.ts`; e2e `platform/account-blocking.spec.ts` |
| AC8 | Blocking or revoking the last active platform administrator is refused with `409`, also under concurrency. | `Features/Platform/Accounts/PlatformAccountChangeDecisionTests.cs`; `Features/Platform/Accounts/PlatformAdministratorConcurrencyTests.cs`; `account-access-dialogs.spec.ts`; `features/platform/accounts/platform-administrator-dialog/platform-administrator-dialog.spec.ts` (the `409` message). Backend and component only: a valid request cannot reach the branch because the self rule and the actor re-check refuse first; it is a safety net proved by rules and concurrency tests. |
| AC9 | Grant / revoke platform administrator requires a fresh passkey grant (plus TOTP when enabled), takes effect on the next request, e-mails the person and is audited. | `GrantPlatformAdministratorTests.cs`; `RevokePlatformAdministratorTests.cs`; `Features/Accounts/Grants/GrantCeremonyTests.cs`; `platform-administrator-dialog.spec.ts`; `shared/grant-ceremony/grant-ceremony.spec.ts`; e2e `platform/platform-administrator.spec.ts` |
| AC10 | The organization detail shows name, logo or initials, status, created date, database name with Copy, the responsible invitation state and a read-only Members section (active and blocked) and Pending invitations, 20 per page each; a member links to the account detail. | `Features/Platform/Organizations/GetPlatformOrganization/GetPlatformOrganizationTests.cs`; `Features/Platform/Organizations/ListPlatformOrganizationMembers/ListPlatformOrganizationMembersTests.cs`; `Features/Platform/Organizations/ListPlatformOrganizationInvitations/ListPlatformOrganizationInvitationsTests.cs`; `features/platform/organizations/platform-organization-detail-page/platform-organization-detail-page.spec.ts`; `features/platform/organizations/platform-organizations.spec.ts`; e2e `platform/organization-suspension.spec.ts` |
| AC11 | Suspend (Active only, with confirmation): on the next request every member, administrators included, gets the organization-not-found refusal; the organization leaves My organizations and the Security link; open screens return to My organizations with a notice; pending invitations refuse acceptance; administrators are e-mailed; audited. | `Features/Platform/Organizations/SuspendOrganization/SuspendOrganizationTests.cs`; `Features/Platform/Organizations/OrganizationSuspensionAccessTests.cs`; `Features/Organizations/Listing/ListMyOrganizations/ListMyOrganizationsTests.cs`; `SendOrganizationStatusNotificationEmailHandlerTests.cs`; `features/platform/organizations/organization-suspension-dialog/organization-suspension-dialog.spec.ts`; `features/organizations/settings/organization-settings-page/organization-settings-page.spec.ts`; `features/organizations/organizations-page/organizations-page.spec.ts`; e2e `platform/organization-suspension.spec.ts` |
| AC12 | Reactivate returns the organization to Active with access and roles restored and unexpired invitations working; administrators are e-mailed; audited. | `Features/Platform/Organizations/ReactivateOrganization/ReactivateOrganizationTests.cs`; `OrganizationSuspensionAccessTests.cs`; `organization-suspension-dialog.spec.ts`; e2e `platform/organization-suspension.spec.ts` |
| AC13 | Suspending a non-Active or reactivating a non-Suspended organization is refused with `409` (`organization.notActive`, `organization.notSuspended`). | `SuspendOrganizationTests.cs`; `ReactivateOrganizationTests.cs`; `platform-organization-detail-page.spec.ts` (disabled with the reason); `organization-suspension-dialog.spec.ts` (`409`). Backend and component only. |
| AC14 | The Security Platform section links Organizations and Accounts; each page links to the other and back to Security; routes under `/platform/`. | `features/platform/platform-header/platform-header.spec.ts`; `security-page.spec.ts`; `features/platform/organizations/platform-organizations-page/platform-organizations-page.spec.ts`; e2e `platform/platform-accounts.spec.ts`; `visual/platform-administration-screens.spec.ts`. Component and e2e only. |
| AC15 | Account and organization state changes are versioned: a stale version answers `412` and the web reloads with a notice. | `Features/Platform/Accounts/PlatformAccountChangeContract.cs` (run by each account change test class); `SuspendOrganizationTests.cs`; `Features/Platform/Organizations/OrganizationStatusConcurrencyTests.cs`; `Api/Infrastructure/IfMatchHeaderTests.cs`; `account-access-dialogs.spec.ts`; `platform-administrator-dialog.spec.ts`; `organization-suspension-dialog.spec.ts`; e2e `platform/account-blocking.spec.ts` |
| AC16 | `PlatformChanges` allows 30 per 15 minutes per account; `429` with countdown; Valkey down answers `503` before any change. | `Api/Infrastructure/RateLimiting/PlatformRateLimitTests.cs`; `Api/Infrastructure/RateLimiting/RateLimitingOptionsTests.cs`; `Api/Infrastructure/RateLimiting/ValkeyRateLimitTests.cs`; the dialog specs (`429` countdown). Backend and component only. |
| AC17 | en, pt-BR and es; axe zero violations; e-mails in the recipient's language. | `AccountAdministrationNotificationEmailComposerTests.cs`; `OrganizationStatusNotificationEmailComposerTests.cs`; the page and dialog specs; e2e `platform/platform-administration-language.spec.ts`; `visual/platform-administration-screens.spec.ts` (axe) |
| AC18 | Logs, traces and audit hold ids only, no names or e-mails (and no search term). | `Features/Platform/PlatformAdministrationPrivacyTests.cs`; the handler log tests of both notification handlers (backend only) |
| AC19 | Only an active platform administrator with a valid session reaches platform routes, checked on every request; a just-blocked or just-revoked administrator is refused on the next request. | `PlatformAccessTests.cs`; `Features/Platform/Accounts/PlatformAuthorizationRaceTests.cs`; `RevokePlatformAdministratorTests.cs`; `BlockAccountTests.cs`; e2e `platform/platform-administrator.spec.ts` |
| AC20 | The passkey proof is single-use, short-lived and bound to the action and the target account; replaying the request fails. | `GrantPlatformAdministratorTests.cs` (other target, other action, expired, replay); `GrantCeremonyTests.cs`; `shared/grant-ceremony/grant-ceremony.spec.ts` (resource binding); e2e `platform/platform-administrator.spec.ts` (replay) |
| AC21 | Two administrators blocking or revoking each other at once never leave zero active platform administrators; the actor's authorization is re-checked after the lock. | `PlatformAdministratorConcurrencyTests.cs`; `PlatformAuthorizationRaceTests.cs` (backend only: needs a race) |
| AC22 | Block deletes the sessions in the same transaction; unblock revives nothing; recovery for a blocked account sends no code and answers like an unknown account. | `BlockAccountTests.cs`; `UnblockAccountTests.cs`; `SignInBlockRaceTests.cs`; `StartRecoveryTests.cs`; `SendRecoveryCodeEmailTests.cs`; e2e `platform/account-blocking.spec.ts` |
| AC23 | Account search is platform-administrator only; public sign-in and recovery do not distinguish blocked from nonexistent. | `ListPlatformAccountsTests.cs` (`403`); `SignInWithPasskeyTests.cs`; `StartRecoveryTests.cs`; e2e `platform/account-blocking.spec.ts` |
| AC24 | `PlatformChanges` covers every mutating platform action; a search over 100 characters answers `400` `platform.search.tooLong`. | `PlatformRateLimitTests.cs`; `Api/Infrastructure/AntiforgeryTests.cs` (route list); `ListPlatformAccountsTests.cs` (101 characters); `platform-accounts-page.spec.ts` (`maxlength`). Backend and component only. |
| AC25 | Notifications carry no action link (site link only), encode the recipient name and organization and carry no free text from the actor. | `AccountAdministrationNotificationEmailComposerTests.cs`; `OrganizationStatusNotificationEmailComposerTests.cs` (backend only) |
| AC26 | No organization route works for a suspended organization's members, logo and invitations included; the platform keeps seeing everything. | `OrganizationSuspensionAccessTests.cs`; `Features/Organizations/Logo/GetOrganizationLogoTests.cs`; `GetPlatformOrganizationTests.cs`; `Features/Organizations/OrganizationAccessTests.cs`; `organization-settings-page.spec.ts`; e2e `platform/organization-suspension.spec.ts` |

## Threats and mitigations

| Threat (STRIDE) | Mitigation |
|---|---|
| Elevation of privilege: a non-administrator or a just-demoted administrator reaches platform routes | `PlatformAccess` reads the active account and the `PlatformAdministrators` row from the database on every request; changes re-check the actor after the lock (AC3, AC19, AC21). |
| Elevation of privilege: replaying or redirecting a role grant | The grant is bound to actor, action and target account, single-use, short-lived and consumed last, after every decision (AC9, AC20). |
| Tampering: two administrators remove each other, or the last one is lost | `PlatformAdministratorLock` first, then the account or organization row, then the actor re-check and the last-administrator count; `409` `account.lastPlatformAdministrator` as a safety net (AC8, AC21). |
| Tampering: lost update or stale screen | `AdministrationVersion` and the organization `xmin` version with `If-Match`; `412` reloads the screen (AC15). |
| Spoofing: a blocked person keeps or regains access | Block deletes sessions, sign-in challenges, recoveries and grants in the same transaction; unblock also ends any session left by a sign-in/block race; sign-in and recovery answer generically (AC4, AC5, AC22). |
| Information disclosure: account enumeration | Search and detail are platform-administrator only; public screens never distinguish blocked from nonexistent (AC23). |
| Information disclosure: suspended organization leaks | Suspension closes My organizations, settings, logo, members, invitations and invitation acceptance; the platform keeps seeing (AC11, AC26). |
| Information disclosure: names, e-mails or search terms in telemetry | Ids only in logs, traces and audit; `url.query` is nulled on ASP.NET Core spans (AC18). |
| Repudiation | Six audit actions written in the same transaction with the actor and subject (AC4, AC5, AC9, AC11, AC12). |
| Denial of service: floods of platform changes or oversized searches | `PlatformChanges` per account, `503` when Valkey is down; search over 100 characters answers `400` (AC16, AC24). |
| Phishing through notices | E-mails carry only the site link, the encoded name and no actor text (AC25). |

### Residual risks

- Blocking an organization's only administrator leaves that organization without an active administrator until a
  platform administrator unblocks them (memberships stay unchanged by design).
- Member-invitation e-mails already queued still go out after a suspension; their links are refused until
  reactivation.
- A request authenticated just before a block may finish; the next one is refused.
- A notice e-mail may arrive after a later change; each states what changed and when.
- A member's browser may still show a cached logo of a suspended organization (immutable cache).
- The backend suite takes about 21 minutes and needs a clean Podman VM: leftover Testcontainers with Ryuk disabled
  can starve it.
- The pt-BR and es copy has had no native-speaker review.

## Modules

- **Core** `Features/Platform/Accounts/{ListPlatformAccounts, GetPlatformAccount, ListPlatformAccountOrganizations,
  BlockAccount, UnblockAccount, GrantPlatformAdministrator, RevokePlatformAdministrator}`, `PlatformAccountChange*`
  (request, rules, decision, facts, outcome, result), `AccountSessionsEnder`, `Notifications/SendAccountAdministrationNotificationEmail`;
  `Features/Platform/Organizations/{GetPlatformOrganization, ListPlatformOrganizationMembers,
  ListPlatformOrganizationInvitations, SuspendOrganization, ReactivateOrganization}`, `OrganizationStatusChange*`,
  `ResponsibleInvitations`, `PlatformOrganizationStatuses`, `Notifications/SendOrganizationStatusNotificationEmail`;
  `Features/Platform/{PlatformAccess, PlatformAdministratorLock}`, `Features/Organizations/OrganizationRowLock`,
  `Common/Paging/ListPaging` (from `MemberPaging`); grants, sessions, sign-in, recovery, listing, logo and
  organization access extended; `AuditActions` and `AuditEntries.ByPlatform`.
- **Api** `Features/Platform/Accounts/*`, `Features/Platform/Organizations/*` (detail, members, invitations, suspension,
  shared problem and response helpers), `BeginGrant`, problem codes, `IfMatchHeader.ParseCounter`, the
  `PlatformChanges` policy, `url.query` removal in `TelemetryExtensions`, the regenerated OpenAPI document.
- **Worker**: the two notification handlers send the e-mails from the outbox.
- **Web**: `features/platform/{platform.routes, platform-header, platform-page-state, platform-page, platform-detail-load}`,
  `features/platform/accounts/*` (list, detail, block and administrator dialogs), `features/platform/organizations/*`
  (detail, suspension dialog, status helpers), Security and organizations pages, `shared/{member-row, grant-ceremony,
  dialog, date-time, chip}`.
- **e2e**: `platform/{platform-accounts, account-blocking, platform-administrator, organization-suspension,
  platform-administration-language}.spec.ts`, `support/platform-flow.ts`, `support/platform-strings.ts`,
  `visual/platform-administration-screens.spec.ts`.

## Data changes

Platform database, additive. Migration `20261209052227_PlatformAdministration`:

- `AspNetUsers.AdministrationVersion`: `integer NOT NULL DEFAULT 1`; every existing account starts at 1.
- `AspNetUsers.LastAccessAt`: `timestamp with time zone NULL`. Backfill in the migration: the latest
  `DeviceSessions.LastUsedAt` of the account, else the latest `AuditEntries.OccurredAt` with `Action = 'SignedIn'` for
  that actor, else `NULL` ("Never").
- Index `IX_AspNetUsers_Name_Id` on (`Name`, `Id`) for the ordered account list.

`PlatformAdministrators` and `Organizations` keep their schema: a row means granted (revoke deletes it, history lives in
the audit), `Suspended` already existed and `xmin` stays the organization version. The migration is additive, so no
backup guide is needed.

## API, configuration and i18n

All routes require authorization and antiforgery, answer `Cache-Control: no-store` and open with `PlatformAccess`
(`403` `authorization.forbidden` for anyone else).

| Method and path | Purpose | `If-Match` | Rate limit |
|---|---|---|---|
| `GET /api/platform/accounts?search=&status=&page=` | Accounts, 20 per page by name then id; `status` all, active or blocked | none | none |
| `GET /api/platform/accounts/{accountId}` | Detail with `isPlatformAdministrator`, `activeSessionCount`, `isSelf`, `version` | none | none |
| `GET /api/platform/accounts/{accountId}/organizations?page=` | Memberships not removed with role, membership and organization status | none | none |
| `POST` / `DELETE /api/platform/accounts/{accountId}/block` | Block / unblock, `200` with the detail | account `version` | `PlatformChanges` |
| `POST /api/platform/accounts/{accountId}/platform-administrator` | Grant, body `{ grantId }` | account `version` | `PlatformChanges` |
| `POST /api/platform/accounts/{accountId}/platform-administrator/revocation` | Revoke, body `{ grantId }` | account `version` | `PlatformChanges` |
| `GET /api/platform/organizations/{organizationId}` | Detail with responsible invitation state, `invitationManageable`, `version` | none | none |
| `GET /api/platform/organizations/{organizationId}/members?page=` | Active and blocked members | none | none |
| `GET /api/platform/organizations/{organizationId}/invitations?page=` | Pending member invitations, newest first | none | none |
| `POST` / `DELETE /api/platform/organizations/{organizationId}/suspension` | Suspend / reactivate, `200` with the detail | organization `version` | `PlatformChanges` |
| `DELETE /api/platform/organizations/{organizationId}/invitation` | Cancel the responsible invitation (existing) | none | `PlatformChanges` (new) |
| `POST /api/account/grants` | Accepts `platformAdministrator.grant` and `platformAdministrator.revoke` with a GUID `resourceId`; non-administrators get `403` | none | `Grants` |

- **Rate limit**: `PlatformChanges` is registered in `src/Aspiready.Api/Infrastructure/RateLimiting/{RateLimitPolicies,
  RateLimitingOptions, RateLimitingHostingExtensions}.cs` (default 30 per 15 minutes) and applied in `Program.cs` to
  the `platformAccountChanges` and `platformOrganizationChanges` groups, partitioned per account. Configuration
  `RateLimiting__PlatformChanges__PermitLimit` and `__Window`, documented in `docs/deploy.md`; the e2e Compose file
  raises it to 1000.
- **Problem codes**: `account.notFound` (404), `account.self` (409), `account.lastPlatformAdministrator` (409),
  `account.versionMismatch` (412), `platform.search.tooLong` (400), `organization.notActive` (409),
  `organization.notSuspended` (409); reused `organization.versionMismatch` (412), `organization.notFound`,
  `authorization.forbidden`, `grant.required`, `grant.invalid`, `validation.failed`, `rateLimit.exceeded`,
  `rateLimit.unavailable`.
- **Audit actions**: `AccountBlocked`, `AccountUnblocked`, `PlatformAdministratorGranted`,
  `PlatformAdministratorRevoked`, `OrganizationSuspended`, `OrganizationReactivated`. Sensitive operations
  `platformAdministrator.grant` and `platformAdministrator.revoke`, with the target account id as the resource.
- **No new dependency.**
- **i18n**: the new pages, dialogs, errors and statuses in `messages.xlf`, `messages.pt-BR.xlf` and `messages.es.xlf`,
  plus the two notification e-mail resources in three languages.

## Decisions during execution and review

- **`LastAccessAt`** is set on every sign-in and, for an authenticated session, in the same 5-minute throttled write
  that moves `DeviceSessions.LastUsedAt`, so it survives sign-out and expiry. The migration backfills it from the
  latest session use, then the latest `SignedIn` audit entry, else `NULL`.
- **`AdministrationVersion` is not a concurrency token.** It is the account `If-Match` version, checked explicitly
  under the account row lock and incremented by block, unblock, grant and revoke, so last-access writes, recovery-key
  and TOTP changes never make the platform view stale.
- **Lock order**: `PlatformAdministrators` (`PlatformAdministratorLock`), then the account or organization row, then
  the actor re-check, then the target read. One order everywhere, so no deadlock.
- **Block** deletes sessions, sign-in challenges, recoveries and unconsumed grants in the same transaction, after every
  decision. **Unblock** also ends any session left by the sign-in/block race before setting Active.
- **Inert-session acceptance**: a session row that survives a race against a block is inert while the account is
  Blocked (the authenticator accepts only Active accounts) and is removed on unblock; `SignInBlockRaceTests` proves it, and the sign-in write does not throw.
- **Grant bound to action and target**: grant and revoke use a single-use grant bound to actor, action and target
  account, consumed last, so a lost race answers `grant.invalid` with nothing else changed.
- **A status that does not fit answers `412`** for accounts (block on blocked, grant on an administrator), as in
  members-and-roles; organizations check the version first (`412`), then the status (`409`). Accepted.
- **AC8 is a safety net**: self-actions and the actor re-check refuse first, so the last-administrator branch is
  proved by `PlatformAccountChangeDecisionTests` (constructed facts) and `PlatformAdministratorConcurrencyTests`, with
  no e2e.
- **`PlatformChanges`** covers the six new actions plus the responsible-invitation cancel, which had no limit;
  creation, resend and change e-mail keep their stricter limits and are not charged twice.
- **Suspension closes leaks**: My organizations drops Suspended rows, the organization detail, settings and logo answer
  `404` to members (the logo keeps serving platform administrators), and member invitations are refused at exchange and
  acceptance.
- **Settings errors**: a `403` on settings keeps the "only administrators" state; only a `404` leaves to My
  organizations with the access notice.
- **Telemetry**: `url.query` is nulled on ASP.NET Core spans so search terms never reach traces.
- **Shared pieces**: `app-platform-page-state` and `PlatformPage<T>` (loading, forbidden, not found, error and
  version notices); `shared/dialog` `openDialog` and `dialogConfig` (`openSecurityDialog` stays in accounts);
  `OrganizationAccessNotice.leave`; `DateTimePipe` without seconds (an empty string for an invalid date); the
  `shared/member-row` component with a `rowMeta` grid for Created and Last access (stacked below `sm`, sized to content
  at `lg`); the `app-chip` `secondary` tone for the Plum Platform administrator chip; `shared/grant-ceremony` accepts a
  `resourceId`; `ListPaging` replaces `MemberPaging`.
- **Suspend and Reactivate live only on the organization detail**, not in the list row menu.
- **Provisional navigation**: the pages stay reachable through Account → Security → Platform until the admin shell
  exists; the header already carries its Plum badge and line.
- **Review round 1 fixes**: `AdministrationVersion` kept out of concurrency tokens; unblock ends every session; `url.query`
  dropped from spans explicitly.
- **Review round 2 fixes**: member row meta stacks below `sm` and sizes to its content at `lg`; pt-BR "Situação" for
  the status filter and column; `dialogConfig` moved to `shared/dialog/` so `shared/` imports nothing from `features/`;
  `DateTimePipe` returns an empty string for an invalid date.
- **Screens** were approved by the user on the pt-BR light 1440 captures.

## Later changes

- 2026-12-16, [landing and shells](landing-and-shells.md): the Security Platform section and `platform-header` were replaced by the admin shell (`/platform`, sidebar Organizations and Accounts, Back to app) and the avatar menu entry; AC14's links now live there.
