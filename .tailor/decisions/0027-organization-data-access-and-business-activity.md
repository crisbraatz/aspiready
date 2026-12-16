# 27. Organization data access: membership gate, model split and business activity in the organization database

Status: Accepted · 2026-12-16

## Context

ADR 0004 puts each organization in its own database and resolves the organization from a server-authorized
context. ADR 0007 keeps an inbox and outbox per database and left runtime tenant discovery as an open spike. The
first organization feature (notes, an example the README tells adopters to remove) is the first commit into an
organization database and raised these needs:

- A Wolverine handler cannot take two `DbContext` types, so an organization handler cannot check membership in the
  platform database itself.
- `PlatformDbContext` applies every entity configuration under `Aspiready.Core.Features`, so organization tables
  would leak into the platform model.
- A database whose latest migration failed keeps its earlier `LastMigratedAt` and stays reachable on an old schema.
- Organization features need a business history shown to members. The platform `AuditEntries` table is the
  security audit (authentication, membership, platform and configuration events with a hashed client address). It
  lives outside every organization and is not member-facing. Business events there would put organization data
  in the platform database, break the isolation of ADR 0004 and grow one table with every feature of every
  organization.
- Worker handlers that deliver a message cascaded from an organization handler read only the platform database,
  but still run inside a tenant, so their inbox row lives in the organization database.

## Decision

- **Membership gate.** `OrganizationWorkspace` is the only code that turns an organization id into a Wolverine
  tenant id. It resolves the caller's access in the platform database (Active account, Active membership, Active
  organization; platform administrators without membership get nothing). It answers `404 organization.notFound`
  to every non-member without opening the organization database, and only then calls
  `IMessageBus.InvokeForTenantAsync`. Organization handlers receive the actor as an `OrganizationMember` the
  workspace builds; endpoints never pick a tenant.
- **Commit path.** `InvokeForTenantAsync` is the commit path: Wolverine's tenant-aware EF transaction opens the
  organization database, commits the handler's changes and the outbox together. No `IDbContextOutboxFactory`
  fallback was needed.
- **Model split.** Organization entity configurations carry `[OrganizationDatabase]`. `OrganizationDbContext`
  applies only those, `PlatformDbContext` excludes them, and both keep one migration lineage each (ADR 0004).
- **Schema version check.** The gate also requires the organization's `DatabaseLocation` to be migrated, without
  `LastFailure`, at `OrganizationSchema.CurrentVersion` (the latest `OrganizationDbContext` migration). Otherwise
  it answers `503 organization.unavailable` for that organization only, while the others keep working.
- **Business activity.** Each organization database has an `OrganizationActivities` table: `Id`, `OccurredAt`,
  `ActorAccountId`, `Action`, `SubjectId`, indexed by `(SubjectId, OccurredAt)`.
  - A feature writes its activity row in the same transaction as the change it describes, through the handler's
    organization `DbContext`.
  - Rows hold ids only: no titles, contents, names, e-mail addresses or client addresses.
  - People are resolved at read time from the platform database by `OrganizationPeople`, in one bounded query: an
    Active member shows name and photo, a removed, blocked or unknown person "Former member", a deleted account
    "Deleted account".
  - Rows are kept when their subject is deleted. Retention is unlimited in the template; adopters set their own.
  - `AuditEntries` stays the security audit, and business changes are not duplicated there.
- **Tenant outbox.** Messages cascaded by an organization handler are stored in that organization database's
  outbox in the same transaction and delivered by the Worker. This closes the spike ADR 0007 left open; the proof
  is `CreateNoteTests`, `NoteOutboxTests` and
  `BootstrapRunnerTests.OrganizationDatabaseCreatedWhileTheHostRunsHasItsOwnMessageStorage`.
- **Worker handlers.** A Worker handler that only reads the platform database is marked `[NonTransactional]`.
  Without it Wolverine would look for the organization transaction, and the tenant inbox row would not end
  `Handled`. `NoteOutboxTests` checks that exactly one e-mail is sent and the organization inbox row is handled.
- **Connections.** Each organization database has its own connection pool (`OrganizationConnectionFactory`, 5
  connections per organization and process). The test PostgreSQL runs with `max_connections=1000`
  (`IntegrationFixture`).

Proof by tests: `NoteAccessTests` (non-members get `404` before the organization database is needed; failed or
stale schema gives `503` for that organization only), `OrganizationModelTests` (the two models do not overlap, no
pending model changes), `OrganizationNotesMigrationTests` and
`BootstrapRunnerTests.ExistingOrganizationDatabasesReceiveTheNotesMigration` (one lineage applied to existing
databases), `CreateNoteTests` (the note and its activity roll back together), `NoteIsolationTests` and
`NotesPrivacyTests` (ids only).

## Alternatives

- Endpoints resolving the tenant themselves, or Wolverine tenant detection from the route: rejected. Every
  feature would repeat the membership check, and a missed check opens another organization's database.
- A handler taking both contexts: not supported by Wolverine's transactional middleware.
- A namespace list to split the models: rejected; every new organization feature would have to edit it.
- Answering 500 for an organization on an old schema: rejected; an organization's failure must be isolated and
  explicit.
- Platform `AuditEntries` for business events: rejected (isolation, volume, and the audit is not member-facing).
- One history table per feature: rejected; every feature would rebuild the same columns and reads.
- Event sourcing or temporal tables: rejected as heavy for the template's volume.
- Making Worker handlers transactional against the organization database: rejected; they only read platform data.

## Consequences

- Adopters build organization features by calling `OrganizationWorkspace`, marking configurations with
  `[OrganizationDatabase]` and adding `OrganizationDbContext` migrations that `bootstrap` applies everywhere
  (README, "Build on the template").
- One extra platform query per organization request (the gate), and one platform lookup per page for people labels.
- A failed organization migration makes that organization's features answer `503` until `bootstrap` succeeds.
- Database connections scale with organizations times the pool size, per API and Worker process. Production
  PostgreSQL `max_connections` (or a pooler such as PgBouncer) must be sized for it, and a template with many
  organizations may need a smaller pool.
- Removing a feature keeps its activity rows (ids only) unless the removal migration deletes them.
- Activity is as durable as the organization database and goes with its backup and removal.
