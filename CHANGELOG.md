# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-12-18

### Added

- **Multi-tenant architecture and orchestration**: ASP.NET Core (.NET 10) Minimal API, Wolverine + RabbitMQ messaging with transactional outbox/inbox, Entity Framework Core + PostgreSQL (`platform` database plus a dedicated `org_*` database per organization), Valkey, RustFS S3-compatible private object storage, Caddy HTTPS reverse proxy, Angular 22 + Material 3 + Tailwind CSS v4 frontend, and .NET Aspire 17 local orchestration and Docker Compose publishing.
- **Bootstrap and passwordless authentication**: one-shot `bootstrap` command that creates and migrates databases and sends a single-use installer invitation without seeded passwords; discoverable WebAuthn passkeys; optional TOTP two-factor authentication; single-use step-up grants for sensitive actions; server-side device sessions with list and revoke controls; and two-proof account recovery (e-mail code plus one-time recovery key) with configurable support contacts.
- **Organizations, memberships, and platform administration**: single- or multi-organization mode (`Organizations:AllowMultiple`), asynchronous per-organization database provisioning and migrations, organization configuration and private logo management, member invitations with Administrator and Member roles, role changes, blocking/unblocking, removal with last-administrator protection, and platform administration for accounts, platform administrators, and organization suspension/reactivation.
- **Profile, preferences, and localization**: self-service name and private profile photo management, verified e-mail address changes with security notices, self-service account deletion, synced light/dark/system appearance and language preferences, and full `en`, `pt-BR`, and `es` localization in `multi` or `single` language mode.
- **Landing page, app/admin shells, and example feature**: public landing page, collapsible App and Admin shells backed by an extensible `provideNavigation(...)` registry, and the removable organization-scoped Notes example exercising `OrganizationWorkspace`, `OrganizationDbContext`, `OrganizationActivities`, `OrganizationPeople`, and per-organization outbox e-mail notifications.
- **Security hardening, backups, and observability**: AES-256-GCM encryption at rest for the ASP.NET Core Data Protection key ring with zero-downtime key rotation, general multi-layer API rate limiting plus 24 per-operation policies in Valkey with in-memory fallback, automated client-side encrypted PostgreSQL and RustFS backups (`restic`, `rclone`, `supercronic`) with GFS retention and restore runbook, OpenTelemetry + Aspire Dashboard integration, and Scalar API reference.
- **Branding, adoption tooling, CI, and governance**: single-source `product.json` identity deriving 7 casing variants, unified `brand/` logo staging and drift check, cross-platform one-time `rename.cs` adoption script, OpenAPI + Orval typed Angular client generation with CI drift detection, three-tier test runner (`fast`, `affected`, `full`) with parallel CI matrix and Playwright WCAG 2.2 AA accessibility/localization/visual coverage, single `verify` check, automated stable release workflow, and documentation guides (`branding`, `building-features`, `configuration`, `deploy`, `repository`, `upgrading`, 13 per-capability guides in `docs/capabilities/`, plus contribution, security, support, conduct, and accessibility policies).

[Unreleased]: https://github.com/crisbraatz/aspiready-b2b/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/crisbraatz/aspiready-b2b/releases/tag/v1.0.0
