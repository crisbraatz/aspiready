# aspiready backlog

Post-`v1.0.0` follow-ups, hardening items, and product evolution notes migrated from `.tailor/project.md`.

## Quality & testing

- **Volume load test**: validate the reference volume target (100,000 accounts, 100 organizations, 200 requests/s) with a load test; current capacity numbers are architecture estimates. The organization rate-limit layer adds about two platform queries per organization request.
- **Intermittent backend & E2E flakes**:
  - Investigate an intermittent backend `Assert.Empty` failure seen during earlier features if it recurs (the cross-test e-mail leak was fixed in `IntegrationFixture.ResetAsync`).
  - Find the remaining timeout race under full-run load in `members/manage-members.spec.ts` (block and unblock; passes alone, one race already fixed).
  - Investigate if `shell/keyboard.spec.ts` (one race fixed) or an axe contrast failure on error text in `initial-organization` recur under load (each passed on rerun).
  - Watch if `TotpEnrollmentTests` ever returns 500 instead of 403 under load.
- **Additional E2E coverage**:
  - Platform "Preparing" state and disabled create button (`Organizations:AllowMultiple=false`), currently verified only with mocked responses and component tests.
  - Last-administrator refusal, currently reachable only through a race and covered by backend concurrency tests.
- **Landing & accessibility polish**:
  - Align the landing bottom sheet (under 768 px) enter/exit timing with the project motion tokens instead of Material's defaults.
  - Add a visible cue where the support link opens in a new tab.
  - Native-speaker review of the `pt-BR` and `es` copy for recovery and organization screens and e-mails.
- **Local Podman E2E notes**: keep the Podman VM clean (Ryuk disabled) and avoid overly broad filtered runs that exhaust ephemeral ports. Run local E2E on Podman with `E2E_ENGINE=podman E2E_COMPOSE="podman compose" E2E_HTTPS_PORT=8443 E2E_MAILPIT_PORT=18025` (the local Aspire stack holds 443), and `E2E_BASE_URL=https://localhost:8443 E2E_MAILPIT_URL=http://localhost:18025` for Playwright.

## Hardening & operations

- **Shared-IP anonymous rate limit**: the anonymous general limit (120 req/min) is shared behind one IP address; offices behind a single NAT may need a higher `RateLimiting:General` value. Distributed attacks require edge protection (see `docs/deploy.md`).
- **Docker Hub pull rate limits in CI**: the CI E2E job pulls public images from Docker Hub; watch for anonymous pull rate limits and add a registry mirror or authenticated pulls if they appear.
- **SMTP separation reminder**: Mailpit is local-only with a basic-auth UI (`aspiready` plus a persisted generated secret); staging and production send through the configured SMTP provider.
- **Orphaned object storage cleanup**: add a periodic Worker sweep of unreferenced `orgs/*/logo/` and `accounts/*/photo/` keys or a bucket lifecycle rule so objects left by a failed commit after upload or a reset do not accumulate.
- **Suspended organization queued invitations**: member-invitation e-mails already queued when an organization is suspended still go out (their links are refused); decide whether to suppress delivery on suspended organizations.
- **Only-administrator blocking**: blocking an organization's only administrator leaves it without an active administrator until the account is unblocked; consider a platform action to appoint an administrator.
- **Pending invitation vs. e-mail change**: a pending invitation to an address without an account can be claimed via an e-mail change by whoever controls that mailbox (causing the invitation to fail as invalid); decide whether e-mail change should refuse addresses with pending invitations.

## Product evolution & end-customer fork

- **Custom roles**: support custom organization roles beyond the built-in Administrator and Member.
- **Member views**: expand member-facing detail and colleague features (today only administrators see invitations and blocked members).
- **Audit / history screen**: add an audit/history UI ("Deleted account" is already prepared as the tombstone label).
- **B2C template & showcase topology (decided 2026-12-16, updated 2026-12-18)**: this repository (`crisbraatz/aspiready-b2b`) stays the corporate B2B template (organizations with staff, invitation-only accounts). The end-customer B2C template (`crisbraatz/aspiready-b2c`, open self sign-up, customer role, organizations as data partitions, staff working from the platform panel) will be created as a separate repository forked from `v1.0.0` of `crisbraatz/aspiready-b2b`, adopted with `tailor-adopt-project`, with `crisbraatz/aspiready-b2b` as its upstream for security and foundation fixes. The showcase site lives in a dedicated `crisbraatz/aspiready` repository published to GitHub Pages (`https://crisbraatz.github.io/aspiready`). No self sign-up mode is added here.
