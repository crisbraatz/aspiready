---
name: restic
description: Use when configuring, scripting, or testing encrypted deduplicated backups with restic 0.20.0 (BSD-2-Clause) - environment-driven S3/local repositories, idempotent init, snapshot tagging, GFS retention with forget --prune, repository integrity check, and restore workflows.
---

# restic (0.20.0)

`restic` is a fast, encrypted (AES-256-CTR + Poly1305), deduplicated backup program with native support for S3-compatible object storage, SFTP, local paths, and rclone backends. Sources: see `SOURCE.md`.

## Rules

1. **Pin image by digest**: copy the static `/usr/bin/restic` binary from the official multi-arch image `docker.io/restic/restic:0.20.0@sha256:...` in a multi-stage Dockerfile. Never use `:latest`.
2. **Environment-only secrets**: pass repository URL and credentials strictly via environment variables (`RESTIC_REPOSITORY`, `RESTIC_PASSWORD`, `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY`, `AWS_DEFAULT_REGION`, `RESTIC_CACHE_DIR`), never via CLI arguments (visible in `ps`) or logs.
3. **Idempotent initialization**: test repository existence with `restic cat config >/dev/null 2>&1` and run `restic init` only when absent. Do not rely on `restic snapshots` to probe an uninitialized repository if exit codes differ from network errors.
4. **Uncompressed inputs for deduplication**: dump PostgreSQL databases with `pg_dump --format=custom --compress=0` (or plain uncompressed files) and stage at a stable directory path so `restic` deduplicates across snapshots and reuses parent snapshot metadata.
5. **Explicit grouping on `forget --prune`**: always pass `--tag` and `--group-by host,tags` with `restic forget --keep-daily D --keep-weekly W --keep-monthly M --prune` so host/container-ID changes across container recreations never orphan old snapshot groups.
6. **Periodic integrity checks**: run `restic check` on a recurring schedule (for example weekly) after pruning to detect structural corruption early.
7. **Serialize operations**: protect `backup`, `forget --prune`, `check`, and `restore` with a lock (such as `flock`) so overlapping runs do not hit restic repository lock contention.
8. **Persistent cache directory**: mount `RESTIC_CACHE_DIR` on a writable volume owned by the non-root user so `restic` does not redownload repository index metadata on every container restart.

## Core commands

```bash
export RESTIC_REPOSITORY="s3:https://s3.example.com/my-backup-bucket"
export RESTIC_PASSWORD="..."
export RESTIC_CACHE_DIR="/var/lib/backup/restic-cache"
export AWS_ACCESS_KEY_ID="..."
export AWS_SECRET_ACCESS_KEY="..."
export AWS_DEFAULT_REGION="us-east-1"

restic cat config >/dev/null 2>&1 || restic init
restic backup --tag aspiready --host aspiready /tmp/backup/staging
restic forget --tag aspiready --group-by host,tags --keep-daily 14 --keep-weekly 8 --keep-monthly 6 --prune
restic check
restic snapshots --tag aspiready
restic restore latest --tag aspiready --target /tmp/backup/restore
```

## References

- [restic 0.20.0 Documentation — Preparing a new repository (S3 & Local)](https://restic.readthedocs.io/en/v0.20.0/030_preparing_a_new_repo.html) — Version: 0.20.0 — Verified: 2026-12-17
- [restic 0.20.0 Documentation — Backing up](https://restic.readthedocs.io/en/v0.20.0/040_backup.html) — Version: 0.20.0 — Verified: 2026-12-17
- [restic 0.20.0 Documentation — Removing backup snapshots (`forget`, `prune`)](https://restic.readthedocs.io/en/v0.20.0/060_forget.html) — Version: 0.20.0 — Verified: 2026-12-17
- [restic 0.20.0 Documentation — Restoring from backup](https://restic.readthedocs.io/en/v0.20.0/050_restore.html) — Version: 0.20.0 — Verified: 2026-12-17
- [restic GitHub Releases](https://github.com/restic/restic/releases/tag/v0.20.0) — Version: 0.20.0 — Verified: 2026-12-17
