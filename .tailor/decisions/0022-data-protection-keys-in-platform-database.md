# 22. Keep Data Protection keys in the platform database

Status: Superseded by ADR 30 · 2026-12-17 (originally Accepted · 2026-12-01)

## Context
The Api signs and encrypts cookies (the invitation acceptance cookie, the session cookie and the
antiforgery cookie) with ASP.NET Core Data Protection. Containers are replaced on every deploy and the Api
may run with more than one replica, so keys kept on the container file system would sign everyone out on each
deploy and would differ between replicas. The platform database is already a required, backed up and
restricted dependency of every service.

## Decision
`AddDataProtection().SetApplicationName("aspiready").PersistKeysToDbContext<PlatformDbContext>()` stores the
key ring in the `DataProtectionKeys` table of the platform database (`IDataProtectionKeyContext`, migrated
with the platform schema). The keys are not encrypted at rest: a container has no certificate store or
operating system key vault to protect an XML encryptor, and a key kept next to the database would add no
protection. The protection is database access control: only the Api, the Worker and the operators reach the
platform database, PostgreSQL is never published to the host in a deployment and database dumps are treated
as secrets. Keys use the framework defaults (automatic rotation every 90 days, old keys kept so existing
cookies still unprotect). Removing the rows signs everyone out and invalidates open invitation links in the
browser, and does not touch passkeys or recovery keys.

## Alternatives
- Keys on a shared file volume: rejected because it adds a stateful volume that must be backed up and
  mounted with the right ownership in every service.
- Keys in Valkey: rejected because Valkey is a cache that may be flushed.
- Keys protected with a certificate: rejected for now because it needs a secret and a certificate rotation
  process that the template does not otherwise have; it can be added with `ProtectKeysWithCertificate`.
- Ephemeral keys: rejected because every deploy would sign everyone out.

## Consequences
- Anyone who can read the platform database can forge cookies; backups and dumps must be protected as
  secrets (see the backup section of `docs/deploy.md`).
- Restoring an older backup restores older keys; cookies issued after the backup stop working.
- Integration tests use the same table, so key handling is exercised end to end.
