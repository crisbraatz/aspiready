# aspiready

## Business

- **Goal**: a reusable multi-tenant SaaS foundation. People describe a business need and start from a
  template that already provides authentication, authorization, organization isolation, persistence,
  messaging, storage, observability and verification conventions, while the code stays maintainable by
  humans as features grow. Authentication, organizations, invitations, recovery and sessions are the
  foundation; the features are what template users build on top of it.
- **Audience**: the author, for his own products, plus external individuals, teams and companies who
  adopt the public template. External adopters need clear documentation, a versioned template and an
  upgrade path.
- **Problem**: every SaaS starts by rebuilding the same hard, security-sensitive base. The template
  removes that work so development time goes to the product.
- **Volume**: small to medium SaaS on a single VPS or a starter AKS cluster: up to 100,000 accounts,
  100 organizations and 200 requests per second at peak (an estimate of about 2,000 to 4,000 simultaneous
  active people, not yet measured). One replica per service by default, small connection pools per database
  (organization pool 3, PostgreSQL `max_connections=800`), a single PostgreSQL instance; replicas are
  configurable.
- **Product purpose**: open-source template under the MIT license in a public repository. Closed-source
  commercial derivatives are allowed. Compliance (LGPD, GDPR and others) is out of scope: each adopter
  handles the rules of its own market.
- **Product languages**: English, Brazilian Portuguese and Spanish (`en`, `pt-BR`, `es`). The localization
  mode is configurable. `multi` (default): the language is detected from the browser among the supported
  ones, falls back to English, the explicit preference is persisted and a language switcher is shown.
  `single`: the configured language is forced everywhere (UI, admin, e-mails), with no browser detection
  and no switcher.

## Platforms and environments

- **Platforms**: web (Angular; landing, app, `/admin` and account areas), HTTP API (OpenAPI, same-origin
  cookie session only; no tokens, API keys or CORS in the foundation) and a Worker (messaging, migrations,
  e-mail).
- **Environments for adopters**: `local`, `staging` and `production`. Staging ships ready and off: it runs only when
  the repository variable `STAGING_ENABLED` is `true`, runs before production and gates it when enabled.
- **Local URLs** (port-less, on 443; reachable from the local network by decision): `https://localhost`
  (app), `https://localhost/api/docs/` (Scalar), `https://dashboard.localhost` (Aspire Dashboard),
  `https://rabbitmq.localhost`, `https://rustfs.localhost`, `https://mailpit.localhost`. Fixed direct host
  ports are also kept (Angular 4200, Api 5080, PostgreSQL 5432, Valkey 6379, RabbitMQ 5672 and 15672,
  RustFS 9000 and 9001, Mailpit 1025 and 8025, dashboard 17025). Only the tools' own logins (RabbitMQ,
  RustFS, dashboard, Mailpit) ask for credentials.

## Stack

Rows marked "not used yet" are approved and pinned here but not yet referenced by any project; the
feature that first uses them adds them at this version.

| Technology | Version | Why |
|---|---|---|
| .NET SDK / runtime, C# | SDK 10.0.405, runtime 10.0.16, C# 14 | LTS release; every dependency has a stable build for it (ADR 0001) |
| ASP.NET Core | 10.0.16 | Minimal APIs, native validation, OpenAPI 3.1, Identity with passkeys |
| .NET Aspire (AppHost, hosting packages, CLI) | 17.0.0 | Composition of every resource locally; generates the Compose file for delivery (ADR 0002) |
| Aspire Dashboard image | `mcr.microsoft.com/aspire/dashboard:17.0.0` | Telemetry viewer in every environment (ADR 0011) |
| Microsoft.Extensions.Hosting / Diagnostics.HealthChecks | 10.0.16 | Host defaults and health checks in Core |
| Microsoft.Extensions.Http.Resilience / ServiceDiscovery | 10.11.1 | HTTP resilience and service discovery as host defaults in Core |
| OpenTelemetry (Exporter.OpenTelemetryProtocol, Extensions.Hosting, Instrumentation.AspNetCore, Http, Runtime) | 1.21.0 | Traces, metrics and logs correlated across Api, Worker and messaging (ADR 0011) |
| Npgsql.OpenTelemetry | 10.0.4 | Database tracing; the EF Core instrumentation is prerelease and excluded |
| PostgreSQL | image `postgres:19.0` | Platform database plus one database per organization (ADR 0004, 0006) |
| Entity Framework Core (+Design, dotnet-ef local tool) | 10.0.16 | ORM with one migration lineage for both database kinds; migrations created with the repository tool manifest |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.4 | PostgreSQL provider for EF Core |
| WolverineFx (+EntityFrameworkCore, +Postgresql, +RabbitMQ, +FluentValidation, +RuntimeCompilation) | 6.66.1 | Messaging, handlers, per-database inbox and outbox (ADR 0005, 0007); runtime code generation in dynamic mode (ADR 0023) |
| FluentValidation | 12.2.0 | Validation in Core through Wolverine |
| RabbitMQ | image `rabbitmq:4.4.1-management` | Durable broker for Wolverine (ADR 0007) |
| Valkey | image `valkey:9.2.1` | Distributed cache and atomic counters, BSD-3-Clause (ADR 0008) |
| Microsoft.Extensions.Caching.Hybrid | 10.11.1, not used yet | L1 memory plus L2 Valkey cache |
| StackExchange.Redis | 3.4.35 | Valkey client for atomic rate-limit counters |
| Microsoft.Extensions.Caching.StackExchangeRedis | 10.0.16, not used yet | L2 cache adapter for HybridCache |
| MailKit | 5.0.0 | SMTP sending from the Worker (ADR 0009) |
| Mailpit | image `axllent/mailpit:v1.34.1` | Local SMTP catcher with basic-auth UI, local only |
| RustFS | image `rustfs/rustfs:1.0.7` | S3-compatible object storage, Apache-2.0 (ADR 0010) |
| AWSSDK.S3 | 4.1.4 | RustFS client: path-style, checksums `WHEN_REQUIRED`, private bucket created at bootstrap (ADR 0010 addendum) |
| ASP.NET Core Identity (+Identity.EntityFrameworkCore) | 10.0.16 | Native passkeys and TOTP over the EF user store (ADR 0013); sessions use a custom server-side scheme (ADR 0025) |
| Net.Codecrete.QrCodeGenerator | 3.2.1 | TOTP enrollment QR code rendered as SVG on the server, no dependencies (ADR 0024) |
| Microsoft.AspNetCore.DataProtection.EntityFrameworkCore | 10.0.16 | Data Protection key ring in the platform database (ADR 0022, superseded by ADR 0030: AES-256-GCM encrypted at rest in strict mode) |
| Microsoft.AspNetCore.OpenApi / Microsoft.Extensions.ApiDescription.Server | 10.0.16 | OpenAPI 3.1 document generated at build time (ADR 0014) |
| Scalar.AspNetCore | 3.4.0 | API reference UI at `/api/docs`, enabled in local and staging (ADR 0014) |
| Caddy | 2.11.9 (digest-pinned) | Single same-origin HTTPS entry in every environment (ADR 0012) |
| Angular | 22.3.0 | Standalone, signals, zoneless frontend (ADR 0015) |
| Angular Material and CDK | 22.3.0 | Accessible components with M3 tokens from the brand |
| Tailwind CSS (+ @tailwindcss/postcss, PostCSS) | 4.3.5 (PostCSS 8.5.34) | Layout, spacing and responsive utilities |
| TypeScript / RxJS / tslib | 6.0.3 / 7.8.2 / 2.9.1 | Angular toolchain |
| @angular/localize | 22.3.0 | Built-in compile-time i18n, one build per locale (ADR 0017) |
| Plus Jakarta Sans / JetBrains Mono (@fontsource-variable) | 5.3.0 each | Self-hosted UI and monospace typefaces, OFL-1.1 |
| Node.js / npm | 26.14.0 / 11.21.3 | Frontend toolchain; Node 26 LTS |
| Orval | 8.51.0 | Angular HttpClient services and types generated from the OpenAPI document (ADR 0014) |
| xunit.v3.mtp-v2 (xUnit v3 on Microsoft.Testing.Platform) | 4.0.3 | Backend test framework (ADR 0018) |
| Testcontainers (+PostgreSql, +RabbitMq, +Redis with the Valkey image), Respawn, NSubstitute, Microsoft.AspNetCore.Mvc.Testing, Aspire.Hosting.Testing | 4.17.0, 7.0.0, 6.2.0, 10.0.16, 17.0.0 | Real containers, per-test cleanup, boundary doubles, in-process API, AppHost smoke |
| Microsoft.Extensions.TimeProvider.Testing | 10.11.1 | `FakeTimeProvider` for expiry and audit times in tests |
| Vitest / jsdom | 5.1.2 / 31.0.1 | Frontend unit tests through `@angular/build:unit-test` (ADR 0019) |
| Playwright / @axe-core/playwright | 1.65.1 / 4.14.1 | End-to-end tests and WCAG 2.2 AA checks (ADR 0019) |
| Meziantou.Analyzer | 3.0.344 | Extra C# analyzers (ADR 0020) |
| ESLint, angular-eslint, typescript-eslint, Prettier | 10.16.0, 22.8.0, 8.74.0, 3.10.1 | Frontend lint and format (ADR 0020) |
| Podman | 6.x locally | Local container runtime for Aspire and Testcontainers |
| GitHub Actions, GHCR | n/a | CI and image registry (ADR 0021) |
| Base images | `aspnet:10.0.16-noble-chiseled`, `runtime:10.0.16-noble-chiseled-extra` (Worker, needs ICU for localized e-mails), `node:26.14.0-alpine`, `caddy:2.11.9`, `postgres:19.0-alpine` (backup), digest-pinned in the project files | Small, non-root runtime images |
| restic / rclone / supercronic | `0.20.0` (digest-pinned), `1.76.1` (digest-pinned), `v0.2.52` (SHA-256 verified) | Automated encrypted deduplicated Compose backups of PostgreSQL and RustFS with GFS retention and non-root scheduling (ADR 0029) |
| gitleaks / osv-scanner | 8.30.1 / 2.7.1 | Local pre-commit and pre-push hooks and CI scans |

## Architecture

- **Style**: modular monolith with vertical slices `Features/<area>/<capability>/<operation>`; two
  deployables (Api and Worker) over a shared Core (ADR 0003).
- **Projects**: `Aspiready.Api` (HTTP, Minimal APIs, OpenAPI, Scalar; owns HTTP concerns), `Aspiready.Core`
  (`Features`, `Infrastructure`, `Common`; business logic, persistence, messaging, host defaults),
  `Aspiready.Worker` (messaging, migrations, e-mail), `Aspiready.AppHost` (Aspire composition),
  `src/web` (Angular), `src/proxy` (Caddyfile and image), `src/backup` (encrypted PostgreSQL and RustFS
  backup container) and a single `Aspiready.Tests` project that mirrors
  the features, with traits `Unit` and `Integration` only.
- **Tenancy**: a platform database plus one database per organization with a common EF model and a single
  migration lineage; the organization comes from a per-tab context authorized by the server; the Worker
  applies migrations to every database and isolates a failing organization (ADR 0004).
- **No ServiceDefaults project**: OpenTelemetry, health checks, service discovery and HTTP resilience are
  `IHostApplicationBuilder` extensions in `Core/Infrastructure`, shared by Api and Worker (ADR 0002).
- **Frontend**: `src/app/features/<area>/<capability>/`, `core/`, `shared/` and `api/generated/` (Orval,
  never hand-edited); lazy routes per area; signals and feature services, no state library; Signal Forms
  (ADR 0016). Sidebar items come from a navigation registry filled by `provideNavigation(...)` in each feature
  (ADR 0026, README "Add navigation items").
- **Comment policy**: zero comments in code in every project and in the frontend. The only exception is XML
  documentation on Api Minimal API handlers and request/response contracts, which feeds OpenAPI and Scalar
  (ADR 0020).
- **Sessions**: server-side device sessions in the platform database; the `__Host-aspiready-session` cookie
  (SameSite=Strict) carries a random value whose hash is checked on every request, no cache (ADR 0025).
  Sensitive operations require a single-use grant from a fresh passkey (plus TOTP when enabled) ceremony.
- **Storable time**: timestamps compared after a database round trip come from `GetStorableUtcNow`
  (truncated to PostgreSQL's microseconds). Account credential changes lock the account row with
  `AccountRowLock` and use store-level calls, never two `UserManager` updates in one unit of work.
- **Rate limits**: a middleware applies general limits per address, account and organization to every `/api`
  request unless excluded, on top of per-operation policies; it falls back to in-memory counters when Valkey is
  down (ADR 0028).
- **Organization data**: organization features open their database only through `OrganizationWorkspace` (membership
  gate, `503 organization.unavailable` on a failed or stale schema) and commit with `InvokeForTenantAsync`; their
  entities carry `[OrganizationDatabase]`; business activity (ids only) lives in `OrganizationActivities`, apart from
  the platform security audit; Worker handlers that only read the platform database are `[NonTransactional]`
  (ADR 0027). Every organization has the same schema; there are no per-organization features.
- **Handlers decide first, mutate last**: a Wolverine handler that returns a failure after changing
  tracked entities still commits them, so validation and every decision happen before the first mutation.
- **Exemplar**: [.tailor/exemplar.md](exemplar.md), mandatory reference for every task.
- **Design memory**: [.tailor/design.md](design.md).

## Delivery

- **Upstream**: public GitHub template with solo maintenance. Open a PR to `main` and require `verify`.
  See [repository policy](../docs/repository.md). The upstream deploy workflow is disabled in GitHub.
  The deployment details below describe an adopter's installation.

- **Runs on**: a Linux VPS with Docker Compose generated by Aspire; Caddy terminates HTTPS (ACME in
  staging and production). Images are published to GHCR and deployed over SSH (ADR 0021).
- **CI file**: `.github/workflows/ci.yml` (backend, contract drift, frontend, e2e, proxy validation, backup,
  osv-scanner, gitleaks).
- **Template releases**: the upstream CI calls `.github/workflows/release.yml` on new stable version
  tags after full verification. Publish source and changelog notes via the tag-only `release` environment.
  This is independent of the deployment workflow for adopters.
- **Deploy pipeline file**: `.github/workflows/deploy.yml` (publishes images and the Compose file after CI
  on `main`) and `.github/workflows/deploy-environment.yml` (reusable SSH deploy per environment).
- **Deploy guide**: `docs/deploy.md`

## Features

| Feature | Record | Delivered |
|---|---|---|
| Organizations: creation, configuration, logo and organization invitations | [features/organizations.md](features/organizations.md) | 2026-12-17 |
| Bootstrap and installer invitation with passkey account | [features/bootstrap-installer-invitation.md](features/bootstrap-installer-invitation.md) | 2026-12-17 |
| Data Protection key ring encryption at rest | [features/data-protection-key-encryption.md](features/data-protection-key-encryption.md) | 2026-12-17 |
| Automated PostgreSQL and RustFS backups in Compose | [features/automated-backups.md](features/automated-backups.md) | 2026-12-17 |
| CI and test tiers | [features/ci-and-test-tiers.md](features/ci-and-test-tiers.md) | 2026-12-17 |
| General API rate limits and connection sizing | [features/general-api-rate-limits.md](features/general-api-rate-limits.md) | 2026-12-16 |
| Organization notes (example business feature, remove before building the product) | [features/organization-notes.md](features/organization-notes.md) | 2026-12-16 |
| Landing and the app, admin and account shells | [features/landing-and-shells.md](features/landing-and-shells.md) | 2026-12-16 |
| Profile and account: name, photo, preferences, e-mail change and account deletion | [features/profile-and-account.md](features/profile-and-account.md) | 2026-12-14 |
| Platform administration: accounts, platform administrators and organization suspension | [features/platform-administration.md](features/platform-administration.md) | 2026-12-09 |
| Members and roles: member invitations, roles, block and remove | [features/members-and-roles.md](features/members-and-roles.md) | 2026-12-09 |
| Account recovery with e-mail code, recovery key and support contacts | [features/account-recovery.md](features/account-recovery.md) | 2026-12-07 |
| Sign-in with passkey, TOTP and device sessions | [features/sign-in-totp-sessions.md](features/sign-in-totp-sessions.md) | 2026-12-02 |

## Pending

### Inherited warnings

None (`warningsBaseline` is null).

### Readability debt

| File | Rule | Fix |
|---|---|---|

## Next steps

1. Validate the volume target (200 requests per second, 100 organizations) with a load test; the capacity
   figures are architecture estimates. The organization rate-limit layer adds about two platform queries per
   organization request.
2. *(Delivered 2026-12-17, [features/automated-backups.md](features/automated-backups.md), ADR 0029)* Automated PostgreSQL and RustFS backups in Compose with per-environment destination and retention.
3. *(Delivered 2026-12-17, [features/data-protection-key-encryption.md](features/data-protection-key-encryption.md), ADR 0030)* Data Protection key ring encrypted at rest in the platform database with AES-256-GCM in strict mode and zero-downtime key rotation.
4. The anonymous general limit (120 per minute) is shared by everyone behind one address; offices behind a single
   address may need a higher `RateLimiting:General` value. Distributed attacks need edge protection
   (`docs/deploy.md`).
5. The bottom sheet on the landing (under 768 px) uses Material's default enter and exit timing, not the motion
   tokens.
6. The CI e2e job pulls public images from Docker Hub; watch for anonymous pull rate limits and add a
   registry mirror or authenticated pulls if they appear.
7. Mailpit is local only and its UI is protected by basic auth (`aspiready` plus a persisted generated
   secret). Staging and production send through the configured SMTP provider.
8. Native-speaker review of the pt-BR and es copy of the recovery and organization screens and e-mails.
9. The support link opens in a new tab without a visible cue; add one.
10. Orphaned logo and photo objects (a failed commit after the upload, or a reset) stay in the bucket; add a
    periodic sweep of unreferenced `orgs/*/logo/` and `accounts/*/photo/` keys or a bucket lifecycle rule.
11. *(Delivered 2026-12-17, [features/organizations.md](features/organizations.md))* Organization names reject control characters (`char.IsControl`, before whitespace collapsing) and Unicode bidirectional characters (`U+061C`, `U+200E`, `U+200F`, `U+202A–U+202E`, `U+2066–U+2069`) with `400 organization.name.invalid` across backend, OpenAPI and Angular (`en`, `pt-BR`, `es`).
12. One intermittent backend `Assert.Empty` failure was seen during features 4 and 5 and not identified (the
    e-mail leak between tests was fixed in `IntegrationFixture.ResetAsync`); find it if it recurs. The e2e
    spec `members/manage-members.spec.ts` (block and unblock) timed out about once per full run under load
    and passed alone; one test race was fixed, find the remaining one.
13. The platform "Preparing" state and the disabled create button (`Organizations:AllowMultiple=false`)
    are verified only with mocked responses and component tests, not end to end.
14. Custom roles beyond the built-in Administrator and Member.
15. *(Delivered 2026-12-17, [features/organizations.md](features/organizations.md))* Organization logo upload now validates missing/malformed `If-Match` (`412`) and buffers the bounded request body in `UploadOrganizationLogoEndpoint` via `ImageContent.ReadBoundedAsync` (`ReadOnlyMemory<byte>`), removing HTTP stream I/O from the handler transaction (matching `UploadAccountPhotoEndpoint`).
16. Members get more detail and colleague features later (only administrators see invitations and blocked
    members today).
17. The last-administrator refusal is reachable only through a race and is covered by backend concurrency
    tests, not end to end.
18. Blocking an organization's only administrator leaves it without an active administrator until the account
    is unblocked; consider a platform action to appoint an administrator.
19. Member-invitation e-mails already queued when an organization is suspended still go out; their links are
    refused.
20. *(Idempotent invitation send delivered 2026-12-17, [features/bootstrap-installer-invitation.md](features/bootstrap-installer-invitation.md))* `SendInvitationEmailHandler` now serializes delivery per `InvitationId` using a PostgreSQL transaction-scoped advisory lock (`pg_advisory_xact_lock`) inside the active EF Core transaction, eliminating duplicate e-mails under concurrent bootstrap runs or broker redeliveries while preserving optimistic-concurrency retries and parallel sends for distinct invitations. Remaining local Podman notes: keep Podman VM clean (Ryuk disabled) and avoid overly broad filtered runs that exhaust ephemeral ports; watch if `TotpEnrollmentTests` ever returns 500 instead of 403 under load.
21. Flaky e2e under load, each passed on rerun: `shell/keyboard.spec.ts` (one race fixed) and an axe contrast
    failure on error text in `initial-organization`; find the causes if they recur.
22. A pending invitation to an address without an account can be claimed through an e-mail change by whoever
    controls that mailbox; the invitation then fails as invalid. Decide whether e-mail change should refuse
    addresses with pending invitations.
23. An audit or history screen: "Deleted account" is the label ready for tombstones there.
24. Local e2e on Podman: `E2E_ENGINE=podman E2E_COMPOSE="podman compose" E2E_HTTPS_PORT=8443
    E2E_MAILPIT_PORT=18025` (the local Aspire stack holds 443), with `E2E_BASE_URL=https://localhost:8443` and
    `E2E_MAILPIT_URL=http://localhost:18025` for Playwright.
25. Decided 2026-12-16: this repository stays the corporate template (organizations with staff, invitation-only
    accounts). An end-customer template (open self sign-up, a customer role, organizations as data partitions,
    staff working from the platform panel) will be a separate repository forked from this template's `v1.0.0`,
    adopted with `tailor-adopt-project`, with this repository as its upstream for security and foundation fixes.
    No self sign-up mode is added here.

### Road to v1.0.0 (decided 2026-12-16, in this order)

1. **CI and test tiers** (delivered 2026-12-17, [features/ci-and-test-tiers.md](features/ci-and-test-tiers.md)):
   fixed `.gitignore` `Icon\r\r` and committed `src/web/src/app/shared/icon/`, added the three-tier runner
   (`scripts/test-tiers.mjs`, `scripts/test-tiers.config.json`), Playwright project routing (`a11y` 12-project
   matrix, `pt-BR`/`es` copy check), dynamic sharded CI with duration-derived timeouts, and grouped weekly
   Dependabot updates.
2. One `tailor-add-feature` / `tailor-change-feature` each, in this order: automated backups (Next steps 2,
   delivered 2026-12-17, [features/automated-backups.md](features/automated-backups.md)), Data Protection key ring
   protection (3, delivered 2026-12-17,
   [features/data-protection-key-encryption.md](features/data-protection-key-encryption.md)), the installer
   invitation race (20, delivered 2026-12-17,
   [features/bootstrap-installer-invitation.md](features/bootstrap-installer-invitation.md)), organization names
   rejecting control and bidirectional characters (11, delivered 2026-12-17,
   [features/organizations.md](features/organizations.md)), logo upload buffered in the endpoint (15, delivered
   2026-12-17, [features/organizations.md](features/organizations.md)).
3. **Release preparation**, the last feature before the tag, with these decisions already approved by the user:
   - Merge the open Dependabot PRs once CI is green (TypeScript 7 only if Angular supports it, otherwise close
     with the reason), then update everything else to the latest stable/LTS: .NET SDK and runtime, NuGet,
     Angular, npm, Node, Aspire, container images, GitHub Actions and YAML versions; full regression; record the
     versions in this file. Do it inside the feature, not through `tailor-update-stack`.
   - Squash migrations: delete all platform and organization migrations and generate one `Initial` per context;
     document how to recreate local and e2e databases.
   - Remove committed junk: unused files, dead code, unreferenced dependencies.
   - Product name from one source with generated variants (display, lower, UPPER, Title, snake_case,
     kebab-case, PascalCase), used by page titles, the three-language e-mails, `index.html` and the TOTP issuer
     default; logos kept in one place (no copy between `brand/` and `src/web/public/brand/`).
   - A cross-platform rename script (for example a .NET 10 file-based app, `dotnet run rename.cs "Acme Portal"`)
     run once at adoption: renames files, folders, projects, namespaces, cookie, storage keys, images and local
     domain from the variants, builds and runs the fast tier, and on success deletes itself, its README section
     and its CI test; on failure it keeps itself and explains what failed.
   - README in plain language, purpose first (corporate multi-tenant template; when to use and when not, e.g.
     open self sign-up is the future end-customer template), with the Aspiready logo (light/dark `picture`) and
     badges in Tailor's sequence adapted (CI, Release, License MIT, Open source, Built with Tailor, Stack
     .NET 10 · Angular 22, PRs welcome; brand Violet) and a section link row; what ships, technologies, run
     locally, test tiers, "Built with AI" (Tailor optional: `.tailor/` memory, ADRs, feature records, business
     rules, exemplar, `AGENTS.md`/`CLAUDE.md` bridges, link github.com/crisbraatz/tailor), customize, build your
     product, versions and upgrades, deploy, license. **The user reviews and approves the README before any
     commit.**
   - Guides: `docs/branding.md`, `docs/building-features.md`, `docs/configuration.md`, `docs/upgrading.md`
     (upstream remote, merge or cherry-pick, conflicts, migrations, effect of the rename), `docs/deploy.md`, and
     `docs/capabilities/` with one guide per delivered capability (authentication and sessions, TOTP, recovery,
     organizations and isolation, members and roles, platform administration, rate limits, messaging
     publish/consume with inbox/outbox, auditing platform and business, storage, e-mail, observability, i18n and
     theme; not the notes example), all linked from the README.
   - `CHANGELOG.md` (Keep a Changelog, SemVer, starting at v1.0.0 with a summary); full test tier runs only on
     version tags and manual dispatch (document how adopters add a schedule).
   - Community guides, issue forms and pull request template were prepared ahead of release.
     Private vulnerability reporting is enabled. Keep personal e-mail addresses out of public reports.
4. Tag `v1.0.0`. Afterwards: fork the end-customer template (item 25).

The foundation capabilities are delivered; the next features are product features built on the shells.

## History

- 2026-12-01 · tailor-new-project · scaffold
- 2026-12-02 · tailor-add-feature · bootstrap and installer invitation with passkey account (exemplar)
- 2026-12-02 · tailor-add-feature · sign-in with passkey, TOTP and device sessions
- 2026-12-07 · tailor-add-feature · account recovery with e-mail code, recovery key and support contacts
- 2026-12-08 · tailor-add-feature · organizations: creation, configuration, logo and organization invitations
- 2026-12-09 · tailor-add-feature · members and roles: member invitations, roles, block and remove
- 2026-12-09 · tailor-add-feature · platform administration: accounts, platform administrators and organization suspension
- 2026-12-14 · tailor-add-feature · profile and account: name, photo, preferences, e-mail change and account deletion (with a .NET 10.0.16 security patch)
- 2026-12-16 · tailor-add-feature · landing and the app, admin and account shells (navigation registry, ADR 0026)
- 2026-12-16 · tailor-add-feature · organization notes: example business feature proving the organization database, outbox and activity (ADR 0027)
- 2026-12-16 · tailor-add-feature · general API rate limits and connection sizing; volume target 100k accounts, 100 organizations, 200 requests per second (ADR 0028)
- 2026-12-17 · tailor-add-feature · CI and test tiers: icon gitignore fix, fast/affected/full runner with duration-derived timeouts, Playwright project routing, sharded CI and grouped Dependabot
- 2026-12-17 · tailor-add-feature · automated PostgreSQL and RustFS backups in Compose with restic 0.20.0, rclone 1.76.1, supercronic v0.2.52, per-environment retention and verified restore (ADR 0029)
- 2026-12-17 · tailor-add-feature · Data Protection key ring encryption at rest with AES-256-GCM, strict no-plaintext mode and key rotation (ADR 0030)
- 2026-12-17 · tailor-change-feature · bootstrap and installer invitation: idempotent invitation e-mail delivery with per-invitation PostgreSQL transaction-scoped advisory lock (`pg_advisory_xact_lock`)
- 2026-12-17 · tailor-change-feature · organizations: reject control and Unicode bidirectional characters in `OrganizationName` (`organization.name.invalid`) across Core, OpenAPI and Angular (`en`, `pt-BR`, `es`)
- 2026-12-17 · tailor-change-feature · organizations: buffer organization logo upload in `UploadOrganizationLogoEndpoint` via `ImageContent.ReadBoundedAsync` before invoking the transactional handler
