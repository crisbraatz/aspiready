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

## Addendum 2026-12-07: AWSSDK.S3 vetting
Evidence only; the decision above is unchanged. Done by hand with the user's approval of `AWSSDK.S3` 4.x, because
the Trail of Bits supply-chain-risk-auditor does not support NuGet (same approach as ADR 0024).

- nuget.org: version 4.1.4 is the latest stable 4.x, published 2026-12-04 (no prerelease), license Apache-2.0, authors
  Amazon Web Services, owner `awsdotnet` (verified), about 736 million downloads. Its only dependency is
  `AWSSDK.Core` [4.1.1.3, 5.0.0); the lock files also resolve `AWSSDK.Extensions.Numerics` 4.1.0 and
  `System.IO.Hashing` 11.0.0 transitively.
- Repository aws/aws-sdk-net: Apache-2.0, not archived, last push 2026-12-07.
- osv.dev API query for `AWSSDK.S3` 4.1.4 returned no advisories. `osv-scanner scan source -r .` (the pre-push hook
  command) after pinning the package and updating the lock files: no issues found.
- Compatibility: against `rustfs/rustfs:1.0.7` in Testcontainers, bucket creation, put, get, delete and a private
  fresh bucket work with `ForcePathStyle = true` and `WHEN_REQUIRED` request and response checksums; the SDK
  defaults (`WHEN_SUPPORTED`, with and without chunk encoding) also worked over plain HTTP, so `WHEN_REQUIRED`
  stays as the explicit, safer setting.
