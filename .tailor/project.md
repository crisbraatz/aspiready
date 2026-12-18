# aspiready

## Business

- **Goal**: reusable corporate multi-tenant SaaS template with passwordless auth, authorization, organization isolation, persistence, messaging, object storage, observability, backups, and test conventions so adopters focus on product features.
- **Audience**: the author and external developers/teams adopting the public versioned template.
- **Problem**: every SaaS rebuilds the same hard, security-sensitive foundation before product work starts.
- **Volume**: single VPS or starter AKS: up to 100,000 accounts, 100 organizations, 200 req/s peak (~2,000–4,000 concurrent active users, estimated); 1 replica/service default, org DB pool 3, PostgreSQL `max_connections=800`, single PostgreSQL instance (ADR 0028).
- **Product purpose**: public MIT open-source template; closed-source commercial derivatives allowed. Compliance (LGPD, GDPR, etc.) is out of scope.
- **Product languages**: `en`, `pt-BR`, `es`. `multi` mode (default: browser detection, `en` fallback, persisted preference, switcher) or `single` mode (one forced language, no switcher).

## Platforms and environments

- **Platforms**: Angular web SPA (landing, app, `/admin`, account), HTTP API (OpenAPI 3.1, same-origin cookie only; no tokens/API keys/CORS), and Worker (messaging, migrations, e-mail).
- **Environments**: `local`, `staging` (off unless `STAGING_ENABLED=true`; gates production when on), `production`.
- **Local URLs** (port-less 443, LAN-reachable): `https://localhost`, `/api/docs/`, `dashboard.localhost`, `rabbitmq.localhost`, `rustfs.localhost`, `mailpit.localhost`. Direct host ports: Angular 4200, Api 5080, Postgres 5432, Valkey 6379, RabbitMQ 5672/15672, RustFS 9000/9001, Mailpit 1025/8025, Dashboard 17025.

## Stack

| Technology | Version | Why |
|---|---|---|
| .NET SDK / runtime / C# | 10.0.405 / 10.0.16 / C# 14 | LTS foundation (ADR 0001) |
| ASP.NET Core / Identity / Data Protection / OpenAPI | 10.0.16 | Minimal APIs, passkeys/TOTP, OpenAPI 3.1, AES-256-GCM key ring (ADR 0013–0014, 0030) |
| .NET Aspire / Dashboard | 17.0.2 / `dashboard:17.0.1` | Local composition, Compose publish, telemetry UI (ADR 0002, 0011) |
| Http.Resilience / ServiceDiscovery / TimeProvider.Testing | 10.11.1 | Core host defaults; deterministic test time |
| OpenTelemetry / Npgsql.OpenTelemetry | 1.22.0 / 1.21.0 (Instrumentation.*) / 10.0.4 | Correlated traces, metrics, logs (ADR 0011) |
| PostgreSQL / EF Core / Npgsql | `postgres:19.0` / 10.0.16 / 10.0.4 | Platform DB + 1 DB/org, single migration lineage (ADR 0004, 0006) |
| WolverineFx (+EF, Pg, RabbitMQ, FluentVal, RuntimeComp) | 7.2.0 | Handlers, per-DB inbox/outbox, dynamic codegen (ADR 0005, 0007, 0023) |
| FluentValidation / QrCodeGenerator | 12.2.0 / 3.2.1 | Core validation; dependency-free SVG TOTP QR (ADR 0024) |
| RabbitMQ / Valkey / StackExchange.Redis | `rabbitmq:4.4.2-management` / `valkey:9.2.2` / 3.5.15 | Durable broker (ADR 0007); BSD cache & counters (ADR 0008); HybridCache 10.11.1 approved |
| MailKit / Mailpit | 5.1.1 / `axllent/mailpit:v1.35.1` | Worker SMTP (ADR 0009); local basic-auth catcher |
| RustFS / AWSSDK.S3 | `rustfs/rustfs:1.0.7` / 4.1.100.1 | Apache-2.0 S3 storage, path-style, `WHEN_REQUIRED` checksums (ADR 0010) |
| Scalar.AspNetCore / Caddy | 3.5.2 / `caddy:2.11.9` (digest-pinned) | `/api/docs` local/staging (ADR 0014); same-origin HTTPS (ADR 0012) |
| Angular / Material / CDK / `@angular/localize` | 22.3.4 (CLI/build 22.3.2) | Standalone, signals, zoneless, M3 tokens, compile-time i18n (ADR 0015–0017) |
| Tailwind / PostCSS / TS / RxJS / Fonts | 4.3.5 / 8.5.35 / 6.0.3 / 7.8.2 / 5.3.1 | Utilities; self-hosted Plus Jakarta Sans & JetBrains Mono |
| Node.js / npm / Orval | 26.15.1 / 11.21.3 / 8.54.0 | Node 26 LTS; generated Angular HttpClient services (ADR 0014) |
| xunit.v3.mtp-v2 / Testcontainers / Respawn / Mvc.Testing | 4.0.4 / 4.17.0 / 7.0.0 / 10.0.16 | Unit + real-container integration tests (ADR 0018) |
| Vitest / jsdom / Playwright / `@axe-core/playwright` | 5.1.2 / 31.3.0 / 1.66.0 / 4.14.1 | Angular unit tests, E2E, WCAG 2.2 AA scans (ADR 0019) |
| Meziantou / ESLint / angular-eslint / ts-eslint / Prettier | 3.0.357 / 10.17.0 / 22.8.0 / 8.76.0 / 3.10.3 | Zero-warning style & static analysis (ADR 0020) |
| Base images / Backup (`restic`, `rclone`, `supercronic`) | `aspnet`/`runtime:10.0.16-noble-chiseled(-extra)`, `node:26.15.1-alpine`, `postgres:19.0-alpine`; 0.20.0 / 1.76.1 / v0.2.52 | Digest/SHA-256-pinned non-root images & Compose backups (ADR 0029) |
| Podman / GitHub Actions / gitleaks / osv-scanner | 6.x / GHCR / 8.30.1 / 2.8.0 | Local containers, CI/CD, secret & vuln scanning (ADR 0021) |

## Architecture

- **Modular monolith**: vertical slices `Features/<area>/<capability>/<operation>`; Api and Worker share `Aspiready.Core`, plus `AppHost`, `src/web`, `src/proxy`, `src/backup`, and `Aspiready.Tests` (`Unit`/`Integration`) (ADR 0003). No ServiceDefaults project; host defaults live in `Core/Infrastructure` (ADR 0002).
- **Tenancy**: platform DB + 1 DB/org with one migration lineage applied only by Worker (ADR 0004). Org features use `OrganizationWorkspace` (`503 organization.unavailable` on stale/failed schema), `InvokeForTenantAsync`, `[OrganizationDatabase]`, IDs-only `OrganizationActivities`, and `[NonTransactional]` on platform-read-only Worker handlers (ADR 0027).
- **Branding & adoption**: repo-root `product.json` drives generated name variants (`ProductIdentity`, `sync-brand.mjs`) for page titles, `index.html`, 3-language `.resx` e-mails, and TOTP issuer. `brand/` holds only image assets (served directly by Angular). `dotnet run rename.cs "<Name>"` renames the template once at adoption, runs fast tests, and self-deletes on success.
- **Frontend**: `features/<area>/<capability>/`, `core/`, `shared/`, `api/generated/` (Orval, never hand-edited); lazy routes, signals, Signal Forms (ADR 0016), feature-registered sidebar via `provideNavigation(...)` (ADR 0026).
- **Security & invariants**: server-side sessions (`__Host-aspiready-session`, `SameSite=Strict`, hashed per request, no cache, ADR 0025); passkey (+TOTP) single-use grants for sensitive actions; AES-256-GCM Data Protection key ring (ADR 0030); Valkey + in-memory fallback rate limits (ADR 0028); `GetStorableUtcNow` + `AccountRowLock`; handlers decide first, mutate last; zero code comments except Api XML docs (ADR 0020).
- **References**: [.tailor/exemplar.md](exemplar.md) (mandatory code reference), [.tailor/design.md](design.md).

## Delivery and repository

- **Product availability and delivery**: public GitHub template (`v1.0.0` SemVer releases via `.github/workflows/release.yml` on stable tags after full CI); adopters fork/clone, run `rename.cs`, and deploy. Upstream deploy workflow is disabled on GitHub.
- **Runs on**: Linux VPS with Aspire-generated Docker Compose; Caddy terminates HTTPS (ACME in staging/prod); images on GHCR deployed over SSH (ADR 0021).
- **Repository**: GitHub `crisbraatz/aspiready-b2b` (`origin`), default branch `main`, public, solo, `saveMode: branch` (PRs to `main`, required `verify` check).
- **CI file**: `.github/workflows/ci.yml` (fast/affected on PR/push; full on version tags & manual dispatch; backend, contract drift, frontend, E2E, proxy, backup, rename, `osv-scanner`, `gitleaks`).
- **CI verification status**: local parity verified; remote verified on GitHub Actions.
- **Deploy pipeline file**: `.github/workflows/deploy.yml` and `.github/workflows/deploy-environment.yml`.
- **Deploy guide**: `docs/deploy.md`
- **Repository protection guide**: `docs/repository.md`

## Features

- [Release preparation (v1.0.0)](features/release-preparation.md) (2026-12-18) — Stack upgrades, migration squash, `product.json` branding, `rename.cs`, docs, `CHANGELOG.md`, Tailor 2.1.0, `README.md`.
- [Organizations](features/organizations.md) (2026-12-17) — Creation, config, buffered logo upload, invitations, control/bidi name checks.
- [Bootstrap and installer invitation](features/bootstrap-installer-invitation.md) (2026-12-17) — Passkey bootstrap & advisory-locked idempotent invitation send (exemplar).
- [Data Protection key encryption](features/data-protection-key-encryption.md) (2026-12-17) — Strict AES-256-GCM DB key ring & zero-downtime rotation (ADR 0030).
- [Automated backups](features/automated-backups.md) (2026-12-17) — Encrypted Compose backups (`restic`, `rclone`, `supercronic`), GFS retention, restore CLI (ADR 0029).
- [CI and test tiers](features/ci-and-test-tiers.md) (2026-12-17) — Fast/affected/full runner, Playwright a11y/locale matrix, sharded CI, Dependabot.
- [General API rate limits](features/general-api-rate-limits.md) (2026-12-16) — Per-IP/account/org middleware with Valkey fallback & pool sizing (ADR 0028).
- [Organization notes](features/organization-notes.md) (2026-12-16) — Example feature proving org DB, outbox, activity (ADR 0027; remove for product).
- [Landing and shells](features/landing-and-shells.md) (2026-12-16) — Single-viewport landing & app/admin/account shells with navigation registry (ADR 0026).
- [Profile and account](features/profile-and-account.md) (2026-12-14) — Name, photo, preferences, e-mail change, account deletion.
- [Platform administration](features/platform-administration.md) (2026-12-09) — Accounts, platform admins, org suspension/reactivation.
- [Members and roles](features/members-and-roles.md) (2026-12-09) — Member invitations, roles, blocking, removal.
- [Account recovery](features/account-recovery.md) (2026-12-07) — E-mail code + recovery key restricted session, support contacts.
- [Sign-in, TOTP and sessions](features/sign-in-totp-sessions.md) (2026-12-02) — Passkeys, optional TOTP, sensitive grants, device sessions (ADR 0025).

## Pending

- **Next milestone**: rename GitHub repo to `crisbraatz/aspiready-b2b`, merge PR 3, tag `v1.0.0`, then fork `crisbraatz/aspiready-b2c` from `v1.0.0` and host the showcase site in `crisbraatz/aspiready` (`crisbraatz.github.io/aspiready`).
- **Post-`v1.0.0` backlog**: [.tailor/backlog.md](backlog.md).

### Inherited warnings

None (`warningsBaseline` is null).

### Readability debt

| File | Rule | Fix |
|---|---|---|

## History

| Date | Command | Summary |
|---|---|---|
| 2026-12-18 | tailor-add-feature | Release prep (v1.0.0): PR #36 upgrades/squash, PR #38 branding/`rename.cs`, PR 3 docs/`CHANGELOG.md`/Tailor 2.1.0 |
| 2026-12-17 | tailor-change-feature | Organizations: buffer logo upload in endpoint via `ImageContent.ReadBoundedAsync` |
| 2026-12-17 | tailor-change-feature | Organizations: reject control and bidi chars in `OrganizationName` |
| 2026-12-17 | tailor-change-feature | Bootstrap: idempotent invitation send via `pg_advisory_xact_lock` |
| 2026-12-17 | tailor-add-feature | Data Protection key ring AES-256-GCM encryption & rotation (ADR 0030) |
| 2026-12-17 | tailor-add-feature | Automated PostgreSQL & RustFS Compose backups (ADR 0029) |
| 2026-12-17 | tailor-add-feature | CI and test tiers: runner, Playwright matrix, sharded CI, Dependabot |
| 2026-12-16 | tailor-add-feature | General API rate limits & connection sizing (ADR 0028) |
| 2026-12-16 | tailor-add-feature | Organization notes example feature (ADR 0027) |
| 2026-12-16 | tailor-add-feature | Landing and app/admin/account shells with navigation registry (ADR 0026) |
| 2026-12-14 | tailor-add-feature | Profile and account + .NET 10.0.16 security patch |
| 2026-12-09 | tailor-add-feature | Platform administration: accounts, admins, org suspension |
| 2026-12-09 | tailor-add-feature | Members and roles: invitations, roles, block, remove |
| 2026-12-08 | tailor-add-feature | Organizations: creation, config, logo, org invitations |
| 2026-12-07 | tailor-add-feature | Account recovery: e-mail code, recovery key, support contacts |
| 2026-12-02 | tailor-add-feature | Sign-in with passkey, TOTP, and device sessions |
| 2026-12-02 | tailor-add-feature | Bootstrap and installer invitation with passkey account (exemplar) |
| 2026-12-01 | tailor-new-project | Initial scaffold |
