<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="brand/aspiready-logo-dark.svg">
  <img src="brand/aspiready-logo-light.svg" alt="Aspiready" width="360">
</picture>

### A production-ready foundation for multi-tenant B2B web products.

Skip rebuilding passkey authentication, per-organization databases, transactional messaging, encrypted backups, and CI from scratch — **start on day one with your actual product**.

[![License: MIT](https://img.shields.io/badge/license-MIT-7118d6.svg)](LICENSE)
[![CI](https://github.com/crisbraatz/aspiready-b2b/actions/workflows/ci.yml/badge.svg)](https://github.com/crisbraatz/aspiready-b2b/actions/workflows/ci.yml)
[![Stack](https://img.shields.io/badge/stack-.NET%2010%20%C2%B7%20Angular%2022-555.svg)](#technologies)
[![Open source](https://img.shields.io/badge/open%20source-yes-2ea44f.svg)](#overview)
[![Built with Tailor](https://img.shields.io/badge/built%20with-Tailor-7118d6.svg)](#built-with-ai)
[![PRs welcome](https://img.shields.io/badge/PRs-welcome-7118d6.svg)](CONTRIBUTING.md)

[Overview](#overview) ·
[What ships](#what-ships) ·
[Run locally](#run-locally) ·
[Customize](#customize-for-your-product) ·
[Build your product](#build-your-product) ·
[Deploy](#deploy)

</div>

---

## Overview

Aspiready is an open-source template for **corporate and B2B multi-tenant web applications**: products where organizations have their own staff, people join by invitation, and every organization's business data lives in its own isolated PostgreSQL database.

- **Architecture**: maintainable modular monolith (ASP.NET Core API, background worker, Angular web app) behind Caddy HTTPS, orchestrated locally with one command via .NET Aspire and deployed to a Linux VPS with Docker Compose.
- **Commercial use**: released under the [MIT License](LICENSE). Closed-source commercial derivatives are welcome. Legal compliance (LGPD, GDPR, SOC 2, and similar) is handled by each adopter for its own market.

## What ships

Every capability below is implemented end to end across backend, worker, Angular UI, accessibility checks, and automated tests:

| Capability | Summary | Guide |
|---|---|---|
| **Authentication & sessions** | Passkey-only WebAuthn sign-in, server-side PostgreSQL sessions, single-use sensitive-operation grants, antiforgery, AES-256-GCM encrypted Data Protection keys | [Authentication and sessions](docs/capabilities/authentication-and-sessions.md) |
| **Two-factor TOTP** | Authenticator app enrollment with server-rendered SVG QR codes, replay protection, and sign-in/grant verification | [TOTP](docs/capabilities/totp.md) |
| **Account recovery** | E-mail verification code, one-time recovery key generation/regeneration, TOTP step, and configurable support contacts | [Account recovery](docs/capabilities/account-recovery.md) |
| **Organizations & isolation** | Platform database plus one PostgreSQL database per organization, single EF Core migration lineage, failure isolation, branding, and suspension | [Organizations and isolation](docs/capabilities/organizations-and-isolation.md) |
| **Members & roles** | Invitation-only corporate onboarding, built-in `Administrator` and `Member` roles, invitation management, blocking, and last-administrator protection | [Members and roles](docs/capabilities/members-and-roles.md) |
| **Platform administration** | Dedicated `/platform` shell for managing accounts, platform administrators, and organizations | [Platform administration](docs/capabilities/platform-administration.md) |
| **API rate limits** | General IP, account, and organization middleware layered with per-operation policies, Valkey atomic counters, and in-memory fallback | [Rate limits](docs/capabilities/rate-limits.md) |
| **Messaging & outbox/inbox** | Wolverine + RabbitMQ quorum queues, transactional inbox/outbox on both platform and organization databases, retries, and dead-lettering | [Messaging](docs/capabilities/messaging.md) |
| **Auditing** | Platform security audit separated from IDs-only organization business activity, with account-deletion tombstones | [Auditing](docs/capabilities/auditing.md) |
| **Object storage** | Private S3-compatible RustFS bucket, bounded upload buffering for photos and logos, and asynchronous cleanup | [Storage](docs/capabilities/storage.md) |
| **Transactional e-mail** | MailKit SMTP delivery from the Worker, Mailpit locally, and three-language templates reading your product name | [E-mail](docs/capabilities/email.md) |
| **Observability** | OpenTelemetry traces, metrics, and logs into the Aspire Dashboard in local, staging, and production environments | [Observability](docs/capabilities/observability.md) |
| **Localization & theme** | Compile-time Angular builds for `en`, `pt-BR`, and `es`, `multi`/`single` language mode, Light/Dark/System theme without flash, WCAG 2.2 AA | [i18n and theme](docs/capabilities/i18n-and-theme.md) |
| **Automated backups** | Non-root Compose backup service with encrypted `restic` + `rclone` PostgreSQL and RustFS snapshots, GFS retention, and verified restore | [Deploy guide — Backups](docs/deploy.md#5-backups) |

The template also includes a small **Organization notes** example feature that proves the full vertical slice (organization database, outbox e-mail, activity log, sidebar registration, E2E tests) and comes with step-by-step instructions to remove it before building your product — see [Building features](docs/building-features.md).

## Technologies

| Layer | Technologies |
|---|---|
| **Backend** | .NET 10 LTS (C# 14), ASP.NET Core Minimal APIs, OpenAPI 3.1, Scalar, ASP.NET Core Identity (passkeys & TOTP) |
| **Data & messaging** | PostgreSQL 19, Entity Framework Core 10, Npgsql, Wolverine 7 (transactional inbox/outbox), FluentValidation, RabbitMQ 4, Valkey 9 |
| **Storage, e-mail & proxy** | RustFS (S3-compatible) + `AWSSDK.S3`, MailKit 5 (Mailpit locally), Caddy 2 (HTTPS reverse proxy) |
| **Frontend** | Angular 22 (standalone, signals, zoneless, `@angular/localize`), Angular Material 3, Tailwind CSS 4, Orval (typed API client), TypeScript 6, Node.js 26 LTS |
| **Orchestration & ops** | .NET Aspire 17 (local stack & Compose publishing), OpenTelemetry, `restic` + `rclone` + `supercronic` backups |
| **Verification & security** | xUnit v3, Testcontainers, Respawn, Vitest, Playwright + `@axe-core/playwright`, Meziantou.Analyzer, ESLint, Prettier, `gitleaks`, `osv-scanner` |

## Run locally

### Prerequisites

- **.NET 10 SDK** (pinned in [global.json](global.json); ensure it is first on `PATH` so build-time OpenAPI generation uses it)
- **Aspire CLI 17.0.2**: `dotnet tool install --global Aspire.Cli --version 17.0.2`
- **Node.js 26.15.1** (pinned in [.nvmrc](.nvmrc); `nvm use`)
- **Container runtime**: Podman or Docker

### Start the stack

Enable the repository git hooks once (`gitleaks` on commit, `osv-scanner` on push):

```bash
git config core.hooksPath .githooks
```

Start and stop the entire local environment with .NET Aspire:

```bash
aspire run
aspire stop
```

Aspire starts PostgreSQL, RabbitMQ, Valkey, RustFS, Mailpit, Caddy, the API, the worker, and the Angular dev server, and prints the dashboard login link. Use `aspire run --detach` to keep your terminal free.

On first run, Aspire prompts for the `installer-email` parameter (persisted to `src/Aspiready.AppHost` user secrets, or pre-configure it with `dotnet user-secrets set "Parameters:installer-email" you@example.com --project src/Aspiready.AppHost`), and `bootstrap` prepares the initial organization and sends the installer invitation e-mail to Mailpit. Open `https://mailpit.localhost` using the `aspiready` user and the generated `mailpit-ui-password` parameter from the Aspire dashboard to accept the invitation and register your passkey.

| Service | Local URL (HTTPS through Caddy) |
|---|---|
| Application | `https://localhost` |
| API reference (Scalar) | `https://localhost/api/docs/` |
| Aspire Dashboard | `https://dashboard.localhost` |
| RabbitMQ management | `https://rabbitmq.localhost` |
| RustFS console | `https://rustfs.localhost` |
| Mailpit inbox | `https://mailpit.localhost` |

## Test tiers

Tests are organized into three tiers driven by [scripts/test-tiers.mjs](scripts/test-tiers.mjs):

```bash
node scripts/test-tiers.mjs fast
node scripts/test-tiers.mjs affected
node scripts/test-tiers.mjs full
```

| Tier | What runs | When it runs in CI |
|---|---|---|
| `fast` | .NET build + unit tests, script tests, brand sync check, Prettier, ESLint, Angular unit tests, all-locale Angular build | Every PR and push to `main` |
| `affected` | `fast` plus only the backend integration areas and Playwright E2E shards impacted by the changed files (with smoke coverage) | Every PR and push to `main` |
| `full` | All 6 parallel backend integration areas and all 6 Playwright E2E shards | Version tags (`v*`) and manual `workflow_dispatch` |

To run backend integration tests locally with Podman, point Testcontainers at the Podman machine socket:

```bash
export DOCKER_HOST=unix://$(podman machine inspect --format '{{.ConnectionInfo.PodmanSocket.Path}}')
export TESTCONTAINERS_DOCKER_SOCKET_OVERRIDE=/run/podman/podman.sock
dotnet test --filter-trait "Category=Integration"
```

If you want scheduled nightly `full` runs in your repository, add a `schedule:` block to `.github/workflows/ci.yml` (`scripts/test-tiers.mjs` automatically resolves `schedule` events to the `full` tier):

```yaml
on:
  schedule:
    - cron: '0 3 * * *'
```

## Built with AI

Aspiready was designed and built using [Tailor](https://github.com/crisbraatz/tailor), an open-source method for building maintainable software with AI coding assistants.

**Using Tailor is completely optional.** The application has zero runtime or build dependency on Tailor — you can ignore or delete `.tailor/` and work with standard .NET and Angular tooling.

If you do use AI coding assistants (such as Claude Code, Codex, Copilot, or Antigravity), the repository ships ready-to-use context so assistants follow your architecture instead of guessing:

- **Project memory**: [.tailor/project.md](.tailor/project.md) (business goals, stack, architecture, delivery) and [.tailor/design.md](.tailor/design.md) (visual system and tokens)
- **Architecture decisions**: [.tailor/decisions/](.tailor/decisions/) (30 ADRs explaining why every foundational choice was made)
- **Feature records & exemplar**: [.tailor/features/](.tailor/features/) and [.tailor/exemplar.md](.tailor/exemplar.md)
- **Business & technology skills**: [.tailor/skills/](.tailor/skills/)
- **Assistant bridges**: [AGENTS.md](AGENTS.md), [CLAUDE.md](CLAUDE.md), and [.github/copilot-instructions.md](.github/copilot-instructions.md)

## Customize for your product

<!-- rename-script:start -->
### Rename the template once at adoption

Right after creating your repository from this template, run the cross-platform `.NET 10` rename script from the repository root:

```bash
dotnet run rename.cs "Acme Portal"
```

The script updates `product.json`, derives all 7 casing variants (`display`, `lower`, `UPPER`, `Title`, `snake_case`, `kebab-case`, `PascalCase`), renames files, folders, projects, namespaces, cookies, storage keys, container image names, backup CLI scripts, and local domains, regenerates the Angular brand and OpenAPI client, formats the solution, and runs the `fast` test tier. On success it deletes itself, this section, and its CI check; on failure it keeps itself and explains what failed.
<!-- rename-script:end -->

- **Branding, logos, and colors**: [docs/branding.md](docs/branding.md) (`product.json`, single-place logos in `brand/`, Material 3 Violet palette, and typography)
- **Configuration reference**: [docs/configuration.md](docs/configuration.md) (localization mode, single vs. multi-organization mode, rate limits, SMTP, storage, Data Protection keys, and backup settings)

## Build your product

Follow [docs/building-features.md](docs/building-features.md) for:

- Adding vertical slices across Core, API, Worker, and Angular
- Registering sidebar navigation items with `provideNavigation(...)`
- Adding organization-scoped tables, migrations, `OrganizationWorkspace` handlers, and activity entries
- Regenerating the OpenAPI document and Orval Angular client
- Removing the bundled **Organization notes** example feature before shipping your product

## Versions and upgrades

Aspiready follows [Semantic Versioning](https://semver.org/) and records every change in [CHANGELOG.md](CHANGELOG.md).

See [docs/upgrading.md](docs/upgrading.md) for how to track the upstream template repository, pull security and foundation updates via merge or cherry-pick, handle EF Core migrations cleanly, and work with upstream updates after running the rename script.

## Deploy

Follow [docs/deploy.md](docs/deploy.md) for step-by-step instructions to deploy to a Linux VPS with Docker Compose and GitHub Actions (including optional `staging` gating, HTTPS certificates via Caddy, Data Protection key rotation, and automated encrypted off-site backups).

See [docs/repository.md](docs/repository.md) for recommended GitHub branch protection and release environment settings.

## License

Released under the [MIT License](LICENSE). Community and project policies: [Contributing](CONTRIBUTING.md) · [Security](SECURITY.md) · [Support](SUPPORT.md) · [Code of Conduct](CODE_OF_CONDUCT.md) · [Accessibility](ACCESSIBILITY.md).
