---
name: rclone
description: Use when syncing or copying S3-compatible object storage (such as RustFS) with rclone 1.76.1 (MIT) in headless containers - environment-variable remote configuration (RCLONE_CONFIG_*), path-style addressing, non-destructive copy for backup staging, and sync for restore.
---

# rclone (1.76.1)

`rclone` synchronizes files and object stores (including S3-compatible endpoints such as RustFS) from a single static binary with full environment-variable configuration. Sources: see `SOURCE.md`.

## Rules

1. **Pin image by digest**: copy `/usr/local/bin/rclone` from the official multi-arch image `docker.io/rclone/rclone:1.76.1@sha256:...` in a multi-stage Dockerfile. Never use `:latest`.
2. **Environment-only remote config**: define S3 remotes strictly via `RCLONE_CONFIG_<REMOTE>_*` environment variables (`TYPE=s3`, `PROVIDER=Other`, `ENDPOINT`, `ACCESS_KEY_ID`, `SECRET_ACCESS_KEY`, `REGION`, `FORCE_PATH_STYLE=true`, `ENV_AUTH=false`), never writing `rclone.conf` files containing secrets or passing secrets on CLI flags.
3. **`copy` for backup staging, `sync` only for confirmed restore**: use `rclone copy` when pulling objects from RustFS into an ephemeral backup staging directory; use `rclone sync` only during an explicitly confirmed restore after ensuring the target bucket exists (`rclone mkdir`).
4. **No Docker socket, zero downtime**: read and restore RustFS exclusively over its internal S3 HTTP endpoint (`http://rustfs:9000`) instead of stopping RustFS or touching its `/data` volume directly.
5. **Avoid leaking credentials or object names**: keep rclone output quiet/summary-only (never `-vv` or `--dump headers` in production logs).

## Core commands

```bash
export RCLONE_CONFIG_RUSTFS_TYPE="s3"
export RCLONE_CONFIG_RUSTFS_PROVIDER="Other"
export RCLONE_CONFIG_RUSTFS_ENDPOINT="http://rustfs:9000"
export RCLONE_CONFIG_RUSTFS_ACCESS_KEY_ID="..."
export RCLONE_CONFIG_RUSTFS_SECRET_ACCESS_KEY="..."
export RCLONE_CONFIG_RUSTFS_REGION="us-east-1"
export RCLONE_CONFIG_RUSTFS_FORCE_PATH_STYLE="true"
export RCLONE_CONFIG_RUSTFS_ENV_AUTH="false"

rclone copy "rustfs:${STORAGE_BUCKET}" "/tmp/backup/staging/rustfs"
rclone mkdir "rustfs:${STORAGE_BUCKET}"
rclone sync "/tmp/backup/restore/rustfs" "rustfs:${STORAGE_BUCKET}"
```

## References

- [rclone Documentation — Overview and Environment Variables](https://rclone.org/docs/#environment-variables) — Version: 1.76.1 — Verified: 2026-12-17
- [rclone Documentation — Amazon S3 / S3-compatible remotes](https://rclone.org/s3/) — Version: 1.76.1 — Verified: 2026-12-17
- [rclone Documentation — `rclone copy` and `rclone sync`](https://rclone.org/commands/rclone_sync/) — Version: 1.76.1 — Verified: 2026-12-17
- [rclone GitHub Releases](https://github.com/rclone/rclone/releases/tag/v1.76.1) — Version: 1.76.1 — Verified: 2026-12-17
