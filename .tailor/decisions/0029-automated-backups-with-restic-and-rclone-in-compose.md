# 29. Automated PostgreSQL and RustFS backups with restic and rclone in Compose

Status: Accepted · 2026-12-17

## Context

Aspiready stores persistent state in two services inside the Docker Compose stack: PostgreSQL 19 (the `platform`
database plus one `org_*` database per organization) and RustFS (a single private S3-compatible bucket holding
organization logos and account photos). Until now, `docs/deploy.md` required operators to take manual backups on
the VPS via `docker compose exec postgres pg_dump` and by stopping RustFS to tar `rustfs-data`.

Several constraints shaped the automated backup design:

- **Sensitive data at rest**: until Data Protection key ring protection at rest lands (Next steps 3), a copy of
  the `platform` database holds both encrypted TOTP secrets and the keys that decrypt them. Every backup leaving
  the VPS must be encrypted client-side before upload.
- **No Docker socket and zero downtime**: stopping RustFS or inspecting other containers from inside a Compose
  container would require mounting the host Docker socket (root-equivalent on the VPS) and causing brief storage
  outages during every backup.
- **Multi-tenant discovery**: organizations are created dynamically, so the backup routine must discover every
  non-template database on the PostgreSQL server automatically rather than hardcoding database names.
- **Per-environment policy**: `production` must fail fast during deploy if off-host backup destination or
  encryption credentials are missing; `staging` and E2E must work cleanly with backups disabled when no
  destination is configured, while still rejecting partial configuration everywhere.
- **Chiseled Worker image**: `Aspiready.Worker` runs on `runtime:10.0.16-noble-chiseled-extra` (no shell, no
  `pg_dump`), so bundling PostgreSQL client tools into the Worker would bloat its attack surface.

## Decision

- **Dedicated `backup` Compose service**: add a publish-mode `backup` Dockerfile resource in `Aspiready.AppHost`,
  built and pushed to GHCR by `deploy.yml` as `ghcr.io/<owner>/aspiready-backup:<sha>`. It runs as a non-root
  user (`UID/GID 10001`), mounts no Docker socket, publishes no host ports, persists cache and health status in
  a named `backup-state` volume, and waits for `postgres` and `rustfs` healthchecks.
- **Pinned toolchain**: build from `docker.io/library/postgres:19.0-alpine` (digest-pinned, exact `pg_dump` /
  `pg_dumpall` / `pg_restore` parity with `postgres:19.0`), copying `restic 0.20.0` from `docker.io/restic/restic`
  (digest-pinned), `rclone 1.76.1` from `docker.io/rclone/rclone` (digest-pinned), and `supercronic v0.2.52`
  (SHA-256 verified for `amd64` and `arm64`).
- **PostgreSQL + RustFS capture**: on every backup run (under `flock` to prevent overlap), dump cluster globals
  (`pg_dumpall --globals-only`) and every non-template database (`pg_dump --format=custom --compress=0` so
  `restic` deduplicates across snapshots), copy the RustFS private bucket over the internal S3 API via `rclone`
  (`RCLONE_CONFIG_RUSTFS_*` env vars, zero downtime), create an encrypted `restic` snapshot (`--tag aspiready
  --host aspiready`), and prune using GFS retention (`restic forget --prune`).
- **Defaults and per-environment overrides**: schedule `0 3 * * *` (daily 03:00 UTC), retention `14` daily / `8`
  weekly / `6` monthly, weekly integrity check `0 4 * * 0` (`restic check`). Every setting is configurable per
  GitHub Environment in `deploy-environment.yml`.
- **Mandatory in production, optional in staging/E2E**: `deploy-environment.yml` fails before SSH if `production`
  lacks `BACKUP_REPOSITORY` or `BACKUP_ENCRYPTION_PASSWORD` (or `BACKUP_S3_ACCESS_KEY`/`BACKUP_S3_SECRET_KEY` for
  `s3:` repositories), or if any environment supplies partial backup settings. When `BACKUP_REPOSITORY` is empty
  in `staging` or E2E, the container enters a healthy idle state and logs once that backups are disabled.
- **Observability and safe restore**: structured JSON logs without secrets or personal data; container healthcheck
  (`aspiready-backup health`) marks the container `unhealthy` if the latest backup or integrity check failed;
  optional `BACKUP_HEALTHCHECK_URL` (`http`/`https` only) receives `/start`, completion, and `/fail` pings for
  external dead-man's-switch monitoring. The `restore <snapshot|latest>` subcommand requires an explicit
  `--confirm-destructive` flag so live databases and buckets cannot be overwritten accidentally.

## Alternatives

- **`rclone` + `age` flat archives**: offers asymmetric public-key encryption on the VPS and self-contained files
  per date, but lacks deduplication (multiplying off-host storage costs across 28+ retained points) and requires
  custom script logic to compute and delete GFS retention sets.
- **Host-side `systemd` timer / `cron` script**: avoids a new container image, but breaks Aspire Compose parity,
  requires manual provisioning on every VPS outside the deploy workflow, and cannot be verified end-to-end inside
  the Compose stack in CI.
- **Running backups inside `Aspiready.Worker`**: rejected because the Worker uses a minimal chiseled runtime
  image without `pg_dump` or shell tooling.

## Consequences

- `deploy.yml` publishes four container images (`api`, `worker`, `proxy`, `backup`) per commit on `main`.
- Operators deploying to `production` must provision an off-host S3-compatible bucket (or configured repository)
  and set `BACKUP_REPOSITORY`, `BACKUP_ENCRYPTION_PASSWORD`, and S3 credentials in the `production` GitHub
  Environment before the first production deploy.
- Residual risk: because `restic forget --prune` deletes obsolete pack files using the configured backup S3
  credentials, a compromised VPS could attempt to delete backups. `docs/deploy.md` recommends a dedicated
  least-privilege bucket credential with provider-side versioning or Object Lock.
- Backup connections stay within the existing `OperationsHeadroom = 10` budget in `ConnectionBudgetTests` because
  `pg_dump` connects to one database at a time sequentially.
