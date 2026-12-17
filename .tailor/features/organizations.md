# Organizations: configuration, creation and logo

Delivered 2026-12-08 · `tailor-add-feature` · changed 2026-12-17 · `tailor-change-feature`

## Problem

The initial organization had no name, no logo and no way to be configured, and platform administrators could not
create further organizations. The installer ended on an "account created" screen with nothing left to do, and an
organization was only a row with a database behind it.

## Solution

An organization now has a unique name, an optional logo and a lifecycle. The responsible person configures it once
after accepting the invitation and only then does it become active. Platform administrators create organizations
from Account → Security → Platform → Organizations by giving a name and the responsible e-mail; the platform
prepares the organization database durably and then e-mails a 24-hour organization invitation. Organization
administrators later rename the organization and change or remove the logo in Settings. Logos pass through a
client-side image funnel so the backend only ever sees PNG, JPEG or WebP within 1 MiB, and they live in the
private RustFS bucket.

## Flow

1. Installer: after the recovery key is confirmed saved, Continue opens `/organizations/{organizationId}/configure`
   (step 4 of 4) instead of the removed account-created screen.
2. A platform administrator opens Platform → Organizations, which lists name (or "Not named yet"), logo or
   initials, status (preparing, needs configuration, active, suspended), the responsible e-mail while an invitation
   is pending, the creation date and the database name with Copy. Paging is 20 per page, newest first.
3. Create asks for the name and the responsible e-mail. One transaction stores the organization
   (`NeedsConfiguration`), its database location `org_<guid N>`, the durable provisioning message and the
   pending organization invitation. With `Organizations:AllowMultiple` off the button is disabled with an
   explanation and the Api answers `409`.
4. The Worker creates and migrates the database idempotently under an advisory lock, then sends the invitation
   e-mail (the creator's page language; the link is `/{locale}/invitation#token=…`). Until then the list shows
   "preparing" and failures retry with back-off.
5. While the invitation is pending and the organization needs configuration the platform administrator can
   resend (the previous link dies, 24 h again), cancel (the organization stays without invitation) or change the
   e-mail (invalidates the previous link and sends to the new address). After a cancel or an expiry, resend and
   change both invite again.
6. Responsible person without an account: the installer-like flow (name, passkey, recovery key), then the
   configuration of that organization with the name prefilled and editable. With an account: the page asks to
   sign in as the invited e-mail, "Join organization" adds the Administrator membership and opens the
   configuration; another account gets a refusal that does not reveal the target e-mail.
7. Configuration stores the name, optional logo, sets `Active` and `ConfiguredAt` and audits it. A client guard on
   every signed-in route sends a person who administers an organization needing configuration to the oldest one;
   with none left they land on Security with the notice "Organization configured".
8. Settings (organization administrators only): rename (unique) and change or remove the logo, every change
   audited and guarded by `If-Match`. Account → Security → Organizations lists the organizations the person
   administers; one organization goes straight to Settings.
9. A suspended organization cannot be configured, renamed or have its logo changed and is not reachable through
   the settings routes.

## Acceptance criteria

Test paths are relative to `tests/Aspiready.Tests/` (backend), `src/web/src/app/` (component) and
`src/web/e2e/` (e2e).

| AC | Given / When / Then | Proved by |
|---|---|---|
| AC1 | After the installer invitation is accepted and the recovery key is confirmed saved, Continue opens the initial organization configuration (step 4 of 4, `/organizations/{organizationId}/configure`) instead of the account-created screen, which is removed. | `features/invitations/acceptance/recovery-key-page/recovery-key-page.spec.ts`; `features/organizations/configuration/organization-configuration-page/organization-configuration-page.spec.ts`; e2e `organizations/initial-organization.spec.ts` |
| AC2 | A signed-in person who administers provisioned organizations in `NeedsConfiguration` lands on the oldest one's configuration (on sign-in and on any signed-in page); after completing it, the next; with none left, Account → Security with the notice "Organization configured". Configuring an `Active` one answers `409` `organization.alreadyConfigured`; one still preparing `409` `organization.preparing`. Enforced by a client guard backed by `GET /api/organizations`; the Api does not block other endpoints meanwhile. | `Features/Organizations/Configuration/ConfigureOrganization/ConfigureOrganizationTests.cs`; `Features/Organizations/Listing/ListMyOrganizations/ListMyOrganizationsTests.cs`; `features/organizations/organization-setup-guard.spec.ts`; e2e `organizations/initial-organization.spec.ts` |
| AC3 | The name is trimmed, internal whitespace runs collapse to one space, has 1–100 characters, and contains no control characters (`char.IsControl`, checked before whitespace collapsing) or Unicode bidirectional characters (`U+061C`, `U+200E`, `U+200F`, `U+202A–U+202E`, `U+2066–U+2069`) (`400` `organization.name.required` / `organization.name.tooLong` / `organization.name.invalid` on field `name`); it is unique case-insensitively through a normalized form (`409` `organization.name.taken` on field `name`); the error shows localized (`en`, `pt-BR`, `es`) on the field on creation, configuration and rename. | `Common/Text/TextCharactersTests.cs`; `Features/Organizations/OrganizationNameTests.cs`; `Features/Platform/Organizations/CreateOrganization/CreateOrganizationTests.cs`; `ConfigureOrganizationTests.cs`; `Features/Organizations/Settings/RenameOrganization/RenameOrganizationTests.cs`; `shared/name-form/name-form.spec.ts`; `shared/organization-name/organization-name.spec.ts` |
| AC4 | The logo is optional. The frontend accepts any image the browser opens; PNG, JPEG and WebP keep their format, SVG, GIF and BMP become PNG, HEIC, AVIF and others become JPEG; quality is fixed (0.92 for JPEG and WebP, PNG lossless); the image is always redrawn on a canvas (no metadata); aspect is kept; the result fits 1 MiB with the long side at most 4096 px, reached only by proportional downscaling; the preview shows the result; an undecodable file shows a localized message asking for JPEG or PNG. On WebKit, WebP input becomes PNG because WebKit cannot encode WebP. | `shared/image-funnel/image-funnel.spec.ts`; `shared/logo-picker/logo-picker.spec.ts`; e2e `organizations/organization-logo.spec.ts` |
| AC5 | The backend accepts only PNG, JPEG and WebP up to 1 MiB, decided by leading bytes; anything else answers `400` `organization.logo.unsupported` or `organization.logo.tooLarge`; the object is stored in RustFS per organization; with RustFS down the UI shows initials, an upload answers `503` `storage.unavailable` with a localized failure and configuration without a logo still works. | `Features/Organizations/Logo/LogoFormatTests.cs`; `Features/Organizations/Logo/UploadOrganizationLogoTests.cs`; `Features/Organizations/Logo/GetOrganizationLogoTests.cs`; `organization-configuration-page.spec.ts`; e2e `organizations/organization-logo.spec.ts` |
| AC6 | Without a logo (or when the image fails to load) an initials placeholder (first letters of the first two words) shows wherever the logo appears. | `shared/organization-logo/organization-logo.spec.ts`; e2e `organizations/organization-logo.spec.ts` |
| AC7 | Completing configuration (`POST /api/organizations/{id}/configuration`) stores the name, makes the organization `Active` with `ConfiguredAt` and writes `OrganizationConfigured` in the same transaction. | `ConfigureOrganizationTests.cs` |
| AC8 | Organization administrators rename (unique) and change or remove the logo in Settings; each change is audited (`OrganizationRenamed`, `OrganizationLogoChanged`, `OrganizationLogoRemoved`); a member gets `403` `authorization.forbidden`, anyone else `404`. Changes carry `If-Match`; a stale version answers `412` `organization.versionMismatch` and the page reloads with a localized message. | `RenameOrganizationTests.cs`; `UploadOrganizationLogoTests.cs`; `Features/Organizations/Logo/RemoveOrganizationLogoTests.cs`; `features/organizations/settings/organization-settings-page/organization-settings-page.spec.ts`; e2e `organizations/organization-settings.spec.ts` |
| AC9 | The "Organizations" link on Security lists the organizations the person administers (logo or initials, name, status); a row opens its Settings (the AC2 guard still sends a needs-configuration one to configuration); with a single organization the link goes straight to Settings. | `ListMyOrganizationsTests.cs`; `Features/Accounts/Security/GetAccountSecurityTests.cs`; `features/organizations/organizations-page/organizations-page.spec.ts`; `features/accounts/security/security-page/security-page.spec.ts`; e2e `organizations/organization-settings.spec.ts` |
| AC10 | The Platform → Organizations link on Security appears only for platform administrators; the page lists name, logo or initials, status, responsible e-mail while pending, creation date and database name with Copy; anyone else gets `403` `authorization.forbidden`. Server paging is bounded (20 per page, newest first). | `Features/Platform/Organizations/ListPlatformOrganizations/ListPlatformOrganizationsTests.cs`; `GetAccountSecurityTests.cs`; `features/platform/organizations/platform-organizations-page/platform-organizations-page.spec.ts`; e2e `platform/platform-organizations.spec.ts` |
| AC11 | Create asks for the name and the responsible e-mail (`400` `invitation.email.format`); in one transaction it creates the organization (`NeedsConfiguration`), its database location `org_<guid N>`, the durable provisioning message and an Administrator organization invitation valid 24 h (`Invitations:OrganizationValidity`), single use, e-mailed in the creator's page language; audited (`OrganizationCreated`, `InvitationPrepared`); a double click does not create two. | `CreateOrganizationTests.cs`; `Features/Invitations/Delivery/SendInvitationEmail/OrganizationInvitationEmailComposerTests.cs`; `SendInvitationEmailHandlerTests.cs`; `features/platform/organizations/create-organization-dialog/create-organization-dialog.spec.ts`; e2e `platform/platform-organizations.spec.ts` |
| AC12 | The invitation is sent only after the database is ready: the Worker creates and migrates idempotently, records the schema version, refreshes the tenant registry, then sends. Failures retry with back-off without blocking other organizations, the list shows "preparing" meanwhile, and a bootstrap run re-queues never-provisioned databases. | `Features/Platform/Organizations/ProvisionOrganizationDatabase/ProvisionOrganizationDatabaseTests.cs`; `Features/Platform/Bootstrap/RunBootstrap/BootstrapRunnerTests.cs`; `Infrastructure/Tenancy/UnprovisionedLocationStartupTests.cs`; e2e `platform/platform-organizations.spec.ts` |
| AC13 | With `Organizations:AllowMultiple` off the create button is disabled with an explanation and the Api answers `409` `organization.multipleNotAllowed`; bootstrap rejects single mode while more than one organization exists. | `CreateOrganizationTests.cs`; `Features/Organizations/OrganizationModeTests.cs`; `platform-organizations-page.spec.ts` |
| AC14 | While the invitation is pending and the organization needs configuration: resend (previous link invalid, new 24 h), cancel (the organization stays without invitation), change e-mail (invalidates the previous, sends to the new address); audited (`InvitationResent`, `InvitationRevoked`, `InvitationRecipientChanged`); an accepted invitation or `Active` organization answers `409` `invitation.notPending`; a change that races another answers `409` `invitation.changed`. | `Features/Invitations/Management/ResendOrganizationInvitation/ResendOrganizationInvitationTests.cs`; `.../RevokeOrganizationInvitation/RevokeOrganizationInvitationTests.cs`; `.../ChangeOrganizationInvitationRecipient/ChangeOrganizationInvitationRecipientTests.cs`; `features/platform/organizations/manage-invitation-dialogs.spec.ts`; e2e `platform/platform-organizations.spec.ts` |
| AC15 | Without an account: installer-like flow (name, passkey, recovery key), then configuration of that organization with the name prefilled and editable; the account gets only the Administrator membership of that organization. | `Features/Invitations/Acceptance/AcceptInvitation/AcceptOrganizationInvitationTests.cs`; `features/invitations/acceptance/invitation-entry-page/invitation-entry-page.spec.ts`; e2e `invitations/accept-organization-invitation.spec.ts` |
| AC16 | With an account: the page asks to sign in (returning to the invitation); signed in as the invited e-mail, "Join organization" makes the person organization administrator and opens configuration; signed in as another account, `403` `invitation.wrongAccount` without revealing the target e-mail. | `Features/Invitations/Acceptance/JoinOrganization/JoinOrganizationTests.cs`; `features/invitations/acceptance/join-organization-page/join-organization-page.spec.ts`; e2e `invitations/join-organization.spec.ts` |
| AC17 | An expired, used or cancelled organization invitation shows the same generic invalid-link message as the installer flow. | `Features/Invitations/Acceptance/ExchangeInvitationToken/ExchangeInvitationTokenTests.cs`; `AcceptOrganizationInvitationTests.cs`; e2e `invitations/accept-organization-invitation.spec.ts` |
| AC18 | A platform administrator, including the installer, can be the responsible of another organization: they become Administrator of that organization only; their platform grant is unchanged. | `CreateOrganizationTests.cs`; `JoinOrganizationTests.cs`; e2e `invitations/join-organization.spec.ts` |
| AC19 | All new screens and states exist in en, pt-BR and es, follow `.tailor/design.md` with existing tokens, pass axe WCAG 2.2 AA in light and dark at 390, 768, 1024 and 1440 px; the language selector keeps the step (typed name kept; an unsaved logo must be picked again). | e2e `visual/organization-screens.spec.ts`; `visual/platform-screens.spec.ts`; `organizations/organization-language.spec.ts` |
| AC20 | Server-side authorization on every request: platform routes need a platform administrator (`403`); settings routes need administration of that specific organization, checked against the membership (no IDOR); non-members get `404` `organization.notFound`, identical to an unknown id; the responsible becomes admin only of their organization; antiforgery on every state-changing route. | `Features/Organizations/OrganizationAccessTests.cs`; foreign-organization cases in every endpoint test; `Api/Infrastructure/AntiforgeryTests.cs` |
| AC21 | Invitation token 256-bit random, only its SHA-256 hash stored, single use, 24 h, fragment plus POST exchange; resend and change e-mail invalidate the previous; expired, used and cancelled share the generic answer; acceptance with an existing account requires the session to be the invited e-mail's account; at most one pending organization invitation per organization (filtered unique index). | `AcceptOrganizationInvitationTests.cs`; `JoinOrganizationTests.cs`; the management tests; `Infrastructure/Persistence/OrganizationsMigrationTests.cs` |
| AC22 | Logo upload: authentication (`401`), antiforgery (`400`), rate limiting (`429`), missing/malformed `If-Match` (`412`), and declared size limit (`RequestSizeLimitAttribute` → `400` `organization.logo.tooLarge`, not `413`) run before the body is read; the endpoint buffers the bounded body (`ImageContent.ReadBoundedAsync`, at most 1 MiB + 16 KiB) into `ReadOnlyMemory<byte>` before invoking the transactional handler (zero HTTP stream I/O inside the database transaction); the handler enforces organization administration authorization (`403`/`404`), version match (`412`), bounded size, and real type from leading bytes whatever `Content-Type` says; the object name is generated by the server; SVG never reaches the server. | `Common/Images/ImageContentTests.cs`; `Api/Features/Organizations/Logo/UploadOrganizationLogoEndpointTests.cs`; `Features/Organizations/Logo/UploadOrganizationLogoTests.cs`; `image-funnel.spec.ts` |
| AC23 | `GET /api/organizations/{id}/logo?v={objectId}` answers with the verified type, `X-Content-Type-Options: nosniff`, `Content-Disposition: inline`, a sandbox CSP and `Cache-Control: private, max-age=31536000, immutable`; the bucket is private and nothing is presigned; only members and platform administrators see it (others `404`); the URL changes on each logo change. | `GetOrganizationLogoTests.cs`; e2e `organizations/organization-logo.spec.ts` |
| AC24 | Per-account Valkey limits: `OrganizationCreation` (10 / 1 h), `OrganizationInvitations` (10 / 15 min), `LogoUploads` (20 / 15 min) and, after review, `OrganizationChanges` (20 / 15 min) on configure and rename; `429` `rateLimit.exceeded` with `Retry-After` and the shared localized notice; Valkey down `503` `rateLimit.unavailable`. | `Api/Infrastructure/RateLimiting/OrganizationRateLimitTests.cs`; `Api/Infrastructure/RateLimiting/RateLimitingOptionsTests.cs`; `create-organization-dialog.spec.ts`; `logo-picker.spec.ts` |
| AC25 | Unique index `IX_Organizations_NormalizedName`; concurrent creations, configurations or renames with the same normalized name: only one wins, the other gets `409` `organization.name.taken` (never `500`); revealing a taken name is accepted among organization administrators. | `CreateOrganizationTests.cs`; `RenameOrganizationTests.cs`; `ConfigureOrganizationTests.cs` |
| AC26 | Audit in the same transaction, with actor, action, time, organization, subject and hashed client address, of creation, provisioning, configuration, rename, logo change and removal, invitation resend, cancel, change e-mail, sending, acceptance and membership grant; logs, traces and audit hold no e-mails, names, object keys or tokens. | `Features/Organizations/OrganizationPrivacyTests.cs`; handler tests above |
| AC27 | The database name comes only from the GUID (`org_` + 32 lowercase hex digits, pattern-checked) as a quoted identifier; provisioning is re-runnable without duplicate effect and safe under concurrent creations. | `Infrastructure/Tenancy/OrganizationDatabaseNameTests.cs`; `ProvisionOrganizationDatabaseTests.cs` |
| AC28 | The organization name is HTML-escaped in the invitation e-mail and appears only in the body, never in a header; the responsible e-mail is one address (≤ 256 characters, no CR/LF, no display name) validated before any lookup. | `OrganizationInvitationEmailComposerTests.cs`; `CreateOrganizationTests.cs`; `ChangeOrganizationInvitationRecipientTests.cs` |
| AC29 | Hand-written readiness checks for Valkey (PING) and RustFS (bucket access), no extra package; either unreachable reports `Degraded` (HTTP 200); PostgreSQL and RabbitMQ still fail readiness. Bootstrap creates the bucket and exits non-zero when RustFS stays unreachable for 60 s. | `Api/Infrastructure/ApiReadinessTests.cs`; `Infrastructure/Storage/StorageReadinessCheckTests.cs`; `Infrastructure/Health/WorkerReadinessTests.cs`; `BootstrapRunnerTests.cs` |

## Threats and mitigations

| Threat (STRIDE) | Mitigation |
|---|---|
| Spoofing: someone else accepts the organization invitation | Installer token rules (single use, 24 h, revoked on resend, change and cancel); an existing account must be signed in as the invited e-mail; the wrong account gets a non-revealing `403` (AC16, AC21). |
| Tampering: client picks organization, role or e-mail | Everything comes from server rows; route ids are authorized per request (AC20, AC21). |
| Tampering: malicious image (polyglot, SVG script, oversized) | SVG is rasterized in the browser; the server accepts only PNG, JPEG and WebP by magic bytes within 1 MiB; delivery with nosniff, inline, exact type and sandbox CSP from a private bucket (AC4, AC5, AC22, AC23). |
| Tampering: lost update or concurrent configure | `If-Match` row version with `412`; a concurrent configure answers `409` `organization.alreadyConfigured`; a changed invitation answers `409` `invitation.changed` (AC8, AC14). |
| Information disclosure: IDOR on organizations or logos | Membership or platform check per request; `404` identical for non-members and unknown ids; only Active accounts count for organization access (AC20, AC23). |
| Information disclosure: personal data in logs, audit or headers | No e-mails, names, keys or tokens in logs, audit or traces; the organization name only HTML-encoded in the e-mail body (AC26, AC28). |
| Repudiation | Audit entries in the same transaction with hashed client address (AC26). |
| Denial of service: creation, invitation, upload or change floods | Per-account Valkey policies including `OrganizationChanges`; `503` when Valkey is down; body limit before buffering (AC22, AC24). |
| Denial of service: provisioning storms | Creation limit, `AllowMultiple`, idempotent provisioning under an advisory lock, back-off retries (AC12, AC13, AC27). |
| Elevation of privilege: SQL identifier injection | Database name only from the server GUID, pattern-checked and quoted (AC27). |
| Elevation of privilege: duplicate names to impersonate an organization | Normalized unique index; the race maps to `409`; control and Unicode bidirectional characters (`U+061C`, `U+200E`, `U+200F`, `U+202A–U+202E`, `U+2066–U+2069`) are rejected on raw input before whitespace collapsing (`400` `organization.name.invalid`) (AC3, AC25). |
| Elevation of privilege: organization invitation grants platform rights | Organization invitations never grant platform administrator; a suspended organization rejects configure, rename and logo (AC15, AC18, AC20). |

### Residual risks

- An orphaned logo object after a failed commit stays in the bucket: it is unreachable and bounded by the rate
  limit; a periodic sweep is optional.
- After a removal the logo stays in browser caches because of the immutable cache.
- An invitation e-mail with a dead link is possible when a revoke wins the race against sending.
- Name-taken enumeration among organization administrators, accepted in AC25 and now rate-limited.
- `Preparing` and the disabled create button are verified only through mocked captures and component tests.
- The pt-BR and es copy has had no native-speaker review.
- One intermittent backend test failure was seen once and not identified.
- Whoever reads the responsible mailbox holds the invitation (as for the installer).
- The server does not re-encode images: a hand-crafted upload by an organization administrator can keep metadata
  chunks inside a valid PNG, JPEG or WebP.
- The Api and the Worker use the RustFS root keys; a dedicated application key with a bucket policy is a follow-up.
- A private browser cache keeps a logo version after sign-out on a shared device.
- An organization whose provisioning keeps failing stays "preparing"; the detail is only in logs and
  `DatabaseLocations.LastFailure`, and every bootstrap run re-queues it.

## Modules

- **Core** `Features/Organizations` (`Organization`, `OrganizationConfiguration`, `OrganizationStatus`,
  `OrganizationName`, `OrganizationNameRules`, `OrganizationOptions`, `OrganizationAccess`,
  `OrganizationAccessLevel`, `OrganizationAdministration`) and the operations `Configuration/ConfigureOrganization`,
  `Listing/ListMyOrganizations`, `Details/GetOrganization`, `Settings/RenameOrganization`,
  `Logo/{UploadOrganizationLogo, RemoveOrganizationLogo, GetOrganizationLogo, DeleteLogoObject}`.
  `Features/Platform/Organizations/{CreateOrganization, ListPlatformOrganizations, ProvisionOrganizationDatabase}`.
  `Features/Invitations/Management/{ResendOrganizationInvitation, RevokeOrganizationInvitation,
  ChangeOrganizationInvitationRecipient}`, `OrganizationInvitationFactory`, `InvitationEmail`,
  `Features/Invitations/Acceptance` (`AcceptInstallerInvitation` renamed `AcceptInvitation`, new `JoinOrganization`),
  the organization invitation e-mail resources in three languages, `Infrastructure/Storage` (`StorageOptions`,
  `ObjectStorage`, `StorageReadinessCheck`), `Infrastructure/Tenancy/ProvisionedDatabase`; bootstrap, audit,
  security summary and the Valkey readiness check extended.
- **Api** `Features/Organizations`, `Features/Platform/Organizations`, `Features/Invitations/Management`,
  `Features/Invitations/Acceptance/{AcceptInvitation, JoinOrganization}`, `IfMatchHeader`, `RequestLanguage`,
  problem codes, rate-limit policies, no-store middleware.
- **Worker**: provisioning listener, logo cleanup listener, RustFS readiness check.
- **Web**: `features/organizations` (routes, service, setup guard, organizations, configuration and settings pages),
  `features/platform/organizations` (page, create, change-responsible and cancel dialogs),
  `features/invitations/acceptance` (join-organization page, entry routing), `features/accounts/security`,
  `shared/{organization-logo, organization-name, image-funnel, logo-picker}`, `core/http/failure-outcome`.
- **e2e**: organizations, platform and invitation specs, the organization flow helper, image fixtures and the
  organization and platform visual sweeps.

## Data changes

Platform database, additive only. Migration `20261207222619_Organizations`:

- `Organizations`: `NormalizedName` (nullable) with the unique index `IX_Organizations_NormalizedName` filtered on
  non-null values, `LogoObjectId`, `LogoContentType` (max 32) and `ConfiguredAt`. `Name` keeps its column; the
  100-character rule is validation. `OrganizationStatus` gains `Suspended` (stored as text).
- `Invitations`: unique index `IX_Invitations_PendingOrganization` on `OrganizationId`, filtered on pending
  organization invitations.
- `DatabaseLocations`: unchanged; "preparing" is derived from `LastMigratedAt IS NULL`.

Existing installations have no named organization and no organization invitation, so nothing is backfilled.
Logo objects live in RustFS under `orgs/{organizationId:N}/logo/{objectId:N}`.

## API, configuration and i18n

| Method and path | Purpose | Rate limit |
|---|---|---|
| `GET /api/organizations` | Organizations the account administers | none |
| `GET /api/organizations/{id}` | Settings view with `version` | none |
| `POST /api/organizations/{id}/configuration` | Configure, set `Active` | `OrganizationChanges` |
| `PUT /api/organizations/{id}/name` | Rename, `If-Match` | `OrganizationChanges` |
| `PUT` / `DELETE /api/organizations/{id}/logo` | Raw image body or removal, `If-Match` | `LogoUploads` (upload) |
| `GET /api/organizations/{id}/logo?v=` | Image bytes | none |
| `GET` / `POST /api/platform/organizations` | List (paged) / create | `OrganizationCreation` (create) |
| `POST /api/platform/organizations/{id}/invitation/resend` | Resend | `OrganizationInvitations` |
| `PUT /api/platform/organizations/{id}/invitation` | Change e-mail or invite again | `OrganizationInvitations` |
| `DELETE /api/platform/organizations/{id}/invitation` | Cancel | none |
| `GET /api/invitations/current` | Adds `kind`, `organizationName`, `accountExists` | `Invitations` |
| `POST /api/invitations/current/acceptance` | Operation renamed `AcceptInvitation`; response adds `organizationId` | `Invitations` |
| `POST /api/invitations/current/membership` | Existing account joins | `Invitations` |
| `GET /api/account/security` | Adds `isPlatformAdministrator` | unchanged |

- **Configuration**: `Organizations__AllowMultiple` (default `false`; the local AppHost and the e2e Compose set it
  `true`; deploy variable `ORGANIZATIONS_ALLOW_MULTIPLE`), `Invitations__OrganizationValidity` (24 h),
  `Storage__ServiceUrl`, `Storage__AccessKey`, `Storage__SecretKey`, `Storage__Bucket` (deploy variable
  `STORAGE_BUCKET`), `RateLimiting__OrganizationCreation`, `OrganizationInvitations`, `LogoUploads`,
  `OrganizationChanges`. Documented in `docs/deploy.md`.
- **Problem codes**: `organization.name.required`, `organization.name.tooLong`, `organization.name.invalid`, `organization.name.taken`,
  `organization.notFound`, `organization.preparing`, `organization.alreadyConfigured`,
  `organization.multipleNotAllowed`, `organization.versionMismatch`, `organization.logo.tooLarge`,
  `organization.logo.unsupported`, `storage.unavailable`, `invitation.email.format`, `invitation.notPending`,
  `invitation.changed`, `invitation.wrongAccount`.
- **Dependency**: `AWSSDK.S3` 4.1.4, vetted by hand (ADR 0010 addendum).
- **i18n**: the new screens, dialogs, errors and statuses in `messages.xlf`, `messages.pt-BR.xlf` and
  `messages.es.xlf`, plus the organization invitation e-mail resources in three languages.

## Decisions during execution and review

- **Database names stay `org_<guid N>`**: no sequential numbering and no new ADR. The platform page shows the
  database name with a Copy button.
- **Unique normalized name**: the user chose unique organization names (the platform administrator provisions
  organizations for companies, never for end customers); uniqueness is case-insensitive on the normalized form.
- **Image funnel**: client-side canvas. The backend accepts only PNG, JPEG and WebP; HEIC, AVIF and other formats
  become JPEG; SVG, GIF and BMP become PNG. Quality is fixed at 0.92; the only adjustment is resizing to fit 1 MiB,
  with the long side at most 4096 px. On WebKit, WebP input becomes PNG because WebKit cannot encode WebP.
- **Invitations are valid for 24 h**, counted from sending, and are re-stamped when provisioning finishes.
- **`Organizations:AllowMultiple`**: default `false`; `true` locally and in e2e. Bootstrap rejects single mode while
  more than one organization exists.
- **Logo storage**: RustFS through `AWSSDK.S3` 4.1.4 with `WHEN_REQUIRED` checksums (ADR 0010 addendum). The Worker
  deletes the previous object after the database change commits.
- **Over-limit uploads answer `400` `organization.logo.tooLarge`**, not `413`; the framework's 413 is mapped.
- **Readiness**: the Valkey and RustFS checks report `Degraded` instead of failing; the RustFS check is registered
  in the Api and the Worker.
- **Concurrency**: rename and logo changes use `If-Match` (rule 28); resend and change e-mail revoke the old row and
  create a new one so the old link dies at once.
- **Review round 1 fixes**:
  - the Suspended status end to end (Core, Api, platform list, organizations list and web), and Suspended
    organizations rejected for configure, rename and logo;
  - a concurrent configure answers `409` `alreadyConfigured`;
  - `409` `invitation.changed` when an invitation changes during a management request;
  - the send handler retries on a concurrency conflict (`DbUpdateConcurrencyException`, scheduled retry);
  - the `OrganizationChanges` rate limit on configure and rename;
  - only Active accounts count for organization access;
  - the a11y and visual fixes from the screen sweeps.
- **Review round 2 fixes**: the step progress bar width, and the web status fallback for an unknown status.
- **Screens** were approved by the user on the pt-BR light 1440 captures.
- Page size reduced to 20 (default and maximum) during members-and-roles.
- The exemplar slice `AcceptInstallerInvitation` was renamed `AcceptInvitation` (route unchanged) instead of
  duplicating it, and `.tailor/exemplar.md` was updated.
- Suspend / Reactivate and the platform organization detail arrived in platform-administration; a settings `404` now
  leaves to My organizations with the access notice.

## Later changes

- 2026-12-16, [landing and shells](landing-and-shells.md): platform pages are reached from the avatar menu (Platform administration) and the admin shell instead of Account → Security; after configuring an organization people land on its overview.
- 2026-12-17, `tailor-change-feature`: `OrganizationName` and `OrganizationNameRules` now reject control characters (`char.IsControl`, before whitespace collapsing) and Unicode bidirectional characters (`U+061C`, `U+200E`, `U+200F`, `U+202A–U+202E`, `U+2066–U+2069`) via shared `TextCharacters` with `400` `organization.name.invalid`, reflected in OpenAPI and localized across `en`, `pt-BR`, and `es` in Angular (`name-form.ts`, `organization-name.ts`, `problem-messages.ts`).
- 2026-12-17, `tailor-change-feature`: `UploadOrganizationLogoEndpoint` now rejects missing/malformed `If-Match` (`412`) before reading the body and buffers the bounded request body (`ImageContent.ReadBoundedAsync`) into `ReadOnlyMemory<byte>` before invoking `UploadOrganizationLogoHandler`, removing HTTP stream I/O from the database transaction (matching `UploadAccountPhotoEndpoint`).

## Verification

| Criterion | Status | Evidence |
|---|---|---|
| AC3 | Verified | `src/Aspiready.Core/Common/Text/TextCharacters.cs`, `src/Aspiready.Core/Features/Organizations/OrganizationName.cs`, `src/Aspiready.Core/Features/Organizations/OrganizationNameRules.cs`, `CreateOrganizationEndpoint.cs`, `ConfigureOrganizationEndpoint.cs`, `RenameOrganizationEndpoint.cs`, `src/web/src/app/shared/name-form/name-form.ts`, `src/web/src/app/shared/organization-name/organization-name.ts`, `src/web/src/app/core/http/problem-messages.ts`, `messages.{xlf,pt-BR.xlf,es.xlf}`; `TextCharactersTests`, `OrganizationNameTests`, `NoteTextTests`, `CreateOrganizationTests`, `ConfigureOrganizationTests`, `RenameOrganizationTests`, `name-form.spec.ts`, `organization-name.spec.ts`. |
| AC22 | Verified | `src/Aspiready.Api/Features/Organizations/Logo/UploadOrganizationLogo/UploadOrganizationLogoEndpoint.cs`, `src/Aspiready.Core/Features/Organizations/Logo/UploadOrganizationLogo/UploadOrganizationLogoCommand.cs`, `src/Aspiready.Core/Features/Organizations/Logo/UploadOrganizationLogo/UploadOrganizationLogoHandler.cs`, `src/Aspiready.Api/openapi/Aspiready.Api.json`; `ImageContentTests`, `UploadOrganizationLogoEndpointTests`, `UploadOrganizationLogoTests`. |
