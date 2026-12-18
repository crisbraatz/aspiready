# Platform administration

Platform administrators manage installation-wide accounts and organizations from a dedicated `/platform` shell. Platform administration is intentionally separated from organization membership: being a platform administrator does not grant read or write access to any organization's business database.

## `/platform` shell and server-enforced authorization

- **Frontend shell and routes**: `/platform` mounts `AdminShell` with lazy-loaded routes for `/platform/organizations`, `/platform/organizations/:organizationId`, `/platform/accounts`, and `/platform/accounts/:accountId`. `platformNavigation` registers the admin links into the `NAVIGATION_ITEMS` multi-provider registry (ADR 0026), and `AccountMenu` shows the **Platform administration** link only when `CurrentAccount.isPlatformAdministrator()` (from `GET /api/account/security`) is `true`.
- **Server-side verification**: Platform routes require an authenticated session and antiforgery validation, and never trust a cookie claim for admin privileges. Every query calls `PlatformAccess.IsActiveAdministratorAsync` (verifying a row in `PlatformAdministrators` and `Account.Status == Active`), and every mutation calls `PlatformAccess.ResolveForLockedChangeAsync` under `PlatformAdministratorLock` (`SELECT 1 FROM "PlatformAdministrators" ORDER BY "AccountId" FOR UPDATE`). Non-administrators receive `403 authorization.forbidden`, which `PlatformPageState` renders with a link back to `/organizations`. Revoking a platform administrator takes effect on their next request.

## Appointing and revoking platform administrators

Platform administrator assignments live in `PlatformAdministrators` (`AccountId` primary key and 1:1 foreign key to `AspNetUsers`, plus `GrantedAt`).

- **Endpoints** (rate limit `platform-changes` 30 / 15 min per account):
  - `POST /api/platform/accounts/{accountId}/platform-administrator` appoints an active account.
  - `POST /api/platform/accounts/{accountId}/platform-administrator/revocation` revokes an existing platform administrator.
- **Sensitive operation grant and concurrency**: Both endpoints require a fresh single-use sensitive operation grant (`platformAdministrator.grant` or `platformAdministrator.revoke`, scoped to `ResourceId = targetAccountId`) in the request body (`403 grant.required` / `403 grant.invalid`) and an `If-Match` header matching `Account.AdministrationVersion` (`412 account.versionMismatch`).
- **Safeguards**: Administrators cannot appoint or revoke themselves (`409 account.self`), and revoking or blocking the last active platform administrator is rejected with `409 account.lastPlatformAdministrator`. Self-deletion enforces the same check via `AccountDeletionBlockers`.

## Managing accounts

- **Listing and inspection**:
  - `GET /api/platform/accounts?search=&status=&page=` returns 20 non-deleted accounts per page ordered by name, supporting `status` (`all`, `active`, `blocked`) and escaped case-insensitive `ILike` search on name or email (max 100 characters, `400 platform.search.tooLong`).
  - `GET /api/platform/accounts/{accountId}` returns profile details, status, `createdAt`, `lastAccessAt`, `isPlatformAdministrator`, `activeSessionCount`, `isSelf`, `version` (`AdministrationVersion`), and `photoVersion` (`404 account.notFound` for deleted or missing accounts).
  - `GET /api/platform/accounts/{accountId}/organizations?page=` lists active and blocked memberships (excluding removed) across all organization statuses.
- **Blocking and unblocking** (rate limit `platform-changes`, `If-Match` `AdministrationVersion`):
  - `POST /api/platform/accounts/{accountId}/block` refuses self-blocking (`409 account.self`) and blocking the last active platform administrator (`409 account.lastPlatformAdministrator`), sets `Account.Status = Blocked`, increments `AdministrationVersion`, and calls `AccountSessionsEnder.EndAllAsync` to delete all `DeviceSessions`, `SignInChallenges`, `AccountRecoveries`, and unconsumed `SensitiveOperationGrants` in the same transaction. Memberships and roles stay intact; sign-in and recovery fail without disclosing the block.
  - `DELETE /api/platform/accounts/{accountId}/block` restores `Account.Status = Active`, clears any leftover auth state via `AccountSessionsEnder.EndAllAsync`, and increments `AdministrationVersion`. Prior sessions do not return.

## Managing organizations

- **Listing and inspection**:
  - `GET /api/platform/organizations?page=&pageSize=` lists up to 20 organizations per page (newest first) with derived `PlatformOrganizationStatus` (`Preparing`, `NeedsConfiguration`, `Active`, `Suspended`), `databaseName`, `responsibleEmail` (while pending), `logoVersion`, and `allowMultiple`.
  - `GET /api/platform/organizations/{organizationId}`, `.../members?page=`, and `.../invitations?page=` let platform administrators inspect organization details, active/blocked memberships, and pending member invitations even when an organization is suspended.
- **Creation and responsible invitation management**:
  - `POST /api/platform/organizations` (rate limit `organization-creation` 10 / 1 hour per account) enforces `Organizations:AllowMultiple` (`409 organization.multipleNotAllowed`) and normalized name uniqueness (`409 organization.name.taken`), creates the `Organization`, `DatabaseLocation`, and `Organization` invitation, and enqueues `ProvisionOrganizationDatabaseCommand` (`201 Created`).
  - Pending organization invitations can be resent (`POST .../invitation/resend`), redirected (`PUT .../invitation`), or revoked (`DELETE .../invitation`).
- **Suspension and reactivation** (`POST` / `DELETE /api/platform/organizations/{organizationId}/suspension`, `If-Match` `Version`, rate limit `platform-changes`):
  - Acquires `PlatformAdministratorLock` and `OrganizationRowLock`, transitioning `Active` <-> `Suspended` (`409 organization.notActive` / `409 organization.notSuspended`).
  - Suspending an organization does **not** revoke user device sessions; instead, it immediately hides the organization from `GET /api/organizations`, rejects member and workspace routes with `404 organization.notFound`, and prevents accepting pending member invitations (`400 invitation.invalid`). Reactivation restores access and unexpired invitations with roles intact.

## Audit and notification side effects

Every platform administration mutation atomically writes a platform `AuditEntry` (recording `ActorAccountId`, `Action`, `OrganizationId`, `SubjectId`, and HMAC-hashed `ClientAddressHash`) and enqueues localized emails through the Wolverine outbox:

- Account block, unblock, admin grant, and admin revoke audit `AccountBlocked`, `AccountUnblocked`, `PlatformAdministratorGranted`, and `PlatformAdministratorRevoked`, and notify the affected user via queue `account-administration-notification-email`.
- Organization suspension and reactivation audit `OrganizationSuspended` and `OrganizationReactivated`, and notify every active organization administrator (with an active account) via queue `organization-status-notification-email`.

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Core/Features/Platform/PlatformAdministrator.cs` | `PlatformAdministrators` entity |
| `src/Aspiready.Core/Features/Platform/PlatformAccess.cs` | Active platform administrator check and locked change helper |
| `src/Aspiready.Core/Features/Platform/PlatformAdministratorLock.cs` | `FOR UPDATE` lock serializing platform administrator changes |
| `src/Aspiready.Core/Features/Platform/Accounts/AccountSessionsEnder.cs` | Revokes sessions, challenges, recoveries, and grants on block/unblock |
| `src/Aspiready.Core/Features/Platform/Accounts/PlatformAccountChangeDecision.cs` | Self-change and last-platform-administrator guardrails |
| `src/Aspiready.Api/Features/Platform/Accounts/GrantPlatformAdministrator/GrantPlatformAdministratorEndpoint.cs` | Grant-protected platform administrator appointment endpoint |
| `src/Aspiready.Api/Features/Platform/Accounts/RevokePlatformAdministrator/RevokePlatformAdministratorEndpoint.cs` | Grant-protected platform administrator revocation endpoint |
| `src/Aspiready.Api/Features/Platform/Organizations/SuspendOrganization/SuspendOrganizationEndpoint.cs` | Organization suspension endpoint |
| `src/Aspiready.Api/Features/Platform/Organizations/ReactivateOrganization/ReactivateOrganizationEndpoint.cs` | Organization reactivation endpoint |
| `src/web/src/app/core/layout/admin-shell/admin-shell.ts` | `/platform` administration shell |
| `src/web/src/app/features/platform/platform.routes.ts` | Lazy-loaded platform administration routes |
| `src/web/src/app/features/platform/platform.navigation.ts` | Admin navigation registry items (ADR 0026) |
