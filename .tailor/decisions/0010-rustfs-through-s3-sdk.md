# 10. Use RustFS through the S3 SDK

Status: Accepted · 2026-12-01

## Context
Files (avatars, attachments) need object storage that runs on the same VPS and can be swapped for any
S3-compatible service.

## Decision
RustFS 1.0.7 (Apache-2.0, image `rustfs/rustfs:1.0.7`, persistent volume) accessed through `AWSSDK.S3` 4.x
with a configurable endpoint and path-style addressing. The bucket and credentials are provisioned at
bootstrap. On an outage the UI shows initials placeholders and localized file-operation failures. S3 SDK v4
checksums are set to `WHEN_REQUIRED` for compatibility.

## Alternatives
- SeaweedFS 4.56: viable alternative.
- MinIO Community Edition: discarded because the project is archived.

## Consequences
- Moving to another S3-compatible store is a configuration change.
- RustFS is young; it is covered by backups and by the S3 abstraction.
