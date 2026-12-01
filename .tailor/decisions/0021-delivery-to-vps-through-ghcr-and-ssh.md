# 21. Deliver to a VPS through GHCR and SSH with optional staging

Status: Accepted · 2026-12-01

## Context
The template targets a single Linux VPS and must deploy without the server holding source code or build
tools, with staging available but off by default.

## Decision
After CI passes on `main`, `deploy.yml` publishes the Api and Worker images with
`dotnet publish /t:PublishContainer` (registry `ghcr.io`, repositories `aspiready-api` and
`aspiready-worker`, tag the commit SHA) and builds the proxy image (Caddy with the embedded Angular builds)
with `docker build`, then runs `aspire publish` to generate the Compose file with image references from the
environment file. `deploy-environment.yml` copies the Compose file over SSH, builds the `.env` file from the
GitHub Environment secrets, and runs `docker compose pull` and `up -d`. Compose uses subnet `172.30.0.0/24`,
restart policy `unless-stopped` and the dashboard image `mcr.microsoft.com/aspire/dashboard:17.0.0` with no
published port. Staging is shipped ready and runs only when the repository variable `STAGING_ENABLED` is
`true`; it deploys first and production then requires manual approval of its GitHub Environment. The
Worker's migrations gate Api readiness. The VPS needs only Docker and a deploy user. Backups of PostgreSQL
and RustFS run in Compose with per-environment destination and retention. `docs/deploy.md` is the guide.

## Alternatives
- `aspire deploy` run on the VPS: rejected because the server would need the toolchain.
- A guide only, without pipelines: rejected.
- Publishing images through experimental Aspire container-registry APIs: rejected in favor of stable tools.

## Consequences
- Rollback means redeploying a previous SHA.
- Credentials live only in GitHub Environment secrets; the pipeline never stores them.
