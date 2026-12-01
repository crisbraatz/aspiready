# Migrations across many tenant databases

Sources: EF Core applying migrations https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying ;
EF Core 9 what's new https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-9.0/whatsnew ;
EF Core 10 what's new https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew ;
PostgreSQL advisory locks https://www.postgresql.org/docs/19/explicit-locking.html ;
PostgreSQL CREATE DATABASE https://www.postgresql.org/docs/19/sql-createdatabase.html .

## Single lineage

One migrations folder on `OrganizationDbContext` (in Core). Every organization database applies the same
migrations in the same order. `PlatformDbContext` has its own lineage (separate folder, separate history
table state because it is a separate database).

CI gate: `dotnet ef migrations has-pending-model-changes`. Since EF Core 9, `Migrate()`/`MigrateAsync()` throws
when the model has pending changes (`RelationalEventId.PendingModelChangesWarning`). Do not suppress the warning
in production.

Always inspect generated migrations (a rename can be generated as drop + add) and test them against a copy of
representative data. Rollback: `Down` operations may lose data; prefer forward fixes.

## Where migrations run

| Strategy (EF docs) | Locking | Use here |
|---|---|---|
| SQL script (`dotnet ef migrations script --idempotent`) | No EF locking | Review-gated changes, DBA path. Idempotent scripts check the history table, so they suit databases at different versions. |
| Migration bundle (`dotnet ef migrations bundle`, `efbundle --connection <cs>`) | Yes | Recommended by docs for automated deployment, but it targets one connection per run. For hundreds of databases you would loop externally. |
| Runtime migration (`MigrateAsync`) | Yes (EF 9+) | The Worker does this per tenant database, because it must also run when new tenant databases are created at runtime. |
| `dotnet ef database update` | Yes | Local development only. |

The EF docs say a separate migration deployment step is still preferred when review, least-privilege credentials,
coordinated rollout or high availability matters. For this project the Worker is that dedicated step:
it is the only process with schema-owner credentials, and Api replicas never migrate.

Rules:

- Never call `Migrate`/`MigrateAsync` in Api startup. Api replicas must not hold schema-change permissions.
- Do not make every replica migrate from its entrypoint. Run a single Worker role (or leader-elect with an advisory lock).
- Use a deployment/migration identity separate from the runtime data identity (EF docs).
- Do not call `EnsureCreatedAsync()` before `MigrateAsync()`; it bypasses migrations and makes `MigrateAsync` fail.
- Do not wrap `MigrateAsync` in an explicit transaction (not supported since EF 9).
- Set the environment explicitly (`DOTNET_ENVIRONMENT=Production`) for tools and bundles, and do not ship
  `appsettings` secrets next to a bundle.

## EF migration locking and what remains uncovered

EF Core 9+ acquires a database-wide lock before applying migrations in `Migrate`/`MigrateAsync`, bundles and
`dotnet ef database update`, and holds it through seeding (`UseSeeding`/`UseAsyncSeeding`). The docs say the locking
mechanism varies by provider and may have provider-specific issues. The Npgsql pages read do not describe
the PostgreSQL mechanism (**[unverified]**, the Npgsql 9.0 release notes page did not mention it). Therefore:

- Treat EF's lock as protection for concurrent migrate calls against the same database.
- Add your own PostgreSQL advisory locks for cross-process coordination of the whole sweep and of
  "create database + migrate + record" sequences, which EF's lock does not cover (the database may not exist yet).

## PostgreSQL advisory locks (documented behavior)

- Application-defined, not enforced by the server; visible in `pg_locks`.
- Session-level: held until explicitly released or the session ends, ignore transaction rollback. Each lock
  needs a matching unlock. Functions: `pg_advisory_lock(key)`, `pg_try_advisory_lock(key)` (returns false instead
  of waiting), `pg_advisory_unlock(key)`.
- Transaction-level: `pg_advisory_xact_lock(key)`, released at commit/rollback, no explicit unlock.
- Keys: a single `bigint` or two `int4`.
- Session-level and transaction-level requests on the same key block each other. A session that already holds
  the lock can take it again.
- Advisory and regular locks share memory sized by `max_locks_per_transaction` x `max_connections`.
- Query evaluation warning: `SELECT pg_advisory_lock(id) FROM foo WHERE ... LIMIT 100` may lock more rows than
  expected; use a subquery.
- Poolers: session-level locks can survive a connection handed to another client (PostgreSQL docs, in the poolers
  note); transaction-level locks are safer under transaction pooling. Npgsql's own pool resets connections on
  return with `DISCARD ALL` (Npgsql performance page), which per PostgreSQL's `DISCARD ALL` documentation
  also releases advisory locks **[PostgreSQL DISCARD page not read in this run]**; still unlock explicitly.

Use a dedicated, non-pooled-in-effect connection held for the duration, and use `pg_try_advisory_lock` so a
second Worker skips instead of blocking.

```csharp
namespace Worker.Migrations;

public sealed class AdvisoryLock : IAsyncDisposable
{
    private readonly NpgsqlConnection _connection;
    private readonly long _key;

    private AdvisoryLock(NpgsqlConnection connection, long key)
    {
        _connection = connection;
        _key = key;
    }

    public static async Task<AdvisoryLock?> TryAcquireAsync(
        string connectionString, long key, CancellationToken cancellationToken)
    {
        NpgsqlConnection connection = new(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using NpgsqlCommand command = new("SELECT pg_try_advisory_lock($1)", connection);
        command.Parameters.AddWithValue(key);
        bool acquired = (bool)(await command.ExecuteScalarAsync(cancellationToken))!;

        if (!acquired)
        {
            await connection.DisposeAsync();
            return null;
        }

        return new AdvisoryLock(connection, key);
    }

    public async ValueTask DisposeAsync()
    {
        await using NpgsqlCommand command = new("SELECT pg_advisory_unlock($1)", _connection);
        command.Parameters.AddWithValue(_key);
        await command.ExecuteScalarAsync();
        await _connection.DisposeAsync();
    }
}
```

(`$1` positional parameters are supported by Npgsql; named parameters also work. **[unverified in pages read]**,
verify at build.)

Key design: fixed constants, documented in one place, for example `MigrationSweepKey` on the platform database
(only one Worker sweeps) and a per-tenant key derived from the organization id (stable 64-bit hash, for example
the first 8 bytes of the organization Guid) on the tenant database. Keys are per database, so the same key
value in different databases does not conflict.

## Worker sweep

```csharp
namespace Worker.Migrations;

public sealed class TenantMigrator(
    ITenantDataSources dataSources,
    IDbContextFactory<PlatformDbContext> platformFactory,
    TimeProvider timeProvider,
    ILogger<TenantMigrator> logger)
{
    public async Task MigrateAsync(OrganizationRecord organization, CancellationToken cancellationToken)
    {
        string connectionString = organization.AdminConnectionString; // schema-owner role
        await using AdvisoryLock? advisory = await AdvisoryLock.TryAcquireAsync(
            connectionString, organization.MigrationLockKey, cancellationToken);

        if (advisory is null)
        {
            logger.LogInformation("Another process migrates {Organization}; skipping.", organization.Id);
            return;
        }

        DbContextOptions<OrganizationDbContext> options =
            new DbContextOptionsBuilder<OrganizationDbContext>()
                .UseNpgsql(connectionString, npgsql => npgsql.SetPostgresVersion(19, 0))
                .Options;

        await using OrganizationDbContext context = new(options);
        try
        {
            await context.Database.MigrateAsync(cancellationToken);
            string? last = (await context.Database.GetAppliedMigrationsAsync(cancellationToken)).LastOrDefault();
            await RecordAsync(organization.Id, last, error: null, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Migration failed for {Organization}", organization.Id);
            await RecordAsync(organization.Id, version: null, exception.Message, cancellationToken);
        }
    }

    private async Task RecordAsync(
        Guid organizationId, string? version, string? error, CancellationToken cancellationToken)
    {
        await using PlatformDbContext platform = await platformFactory.CreateDbContextAsync(cancellationToken);
        await platform.OrganizationDatabases
            .Where(o => o.OrganizationId == organizationId)
            .ExecuteUpdateAsync(
                s =>
                {
                    s.SetProperty(o => o.SchemaVersion, version ?? "unchanged-see-error");
                    s.SetProperty(o => o.LastMigrationAttemptAt, timeProvider.GetUtcNow());
                    s.SetProperty(o => o.LastMigrationError, error);
                },
                cancellationToken);
    }
}
```

Adjust: write the registry columns your platform model defines; do not overwrite `SchemaVersion` with a
placeholder on failure (the snippet is a shape, not final code). `ExecuteUpdateAsync` accepts a regular lambda in
EF 10. If Wolverine mandates its own unit of work for platform writes, route `RecordAsync` through the message
handler (do not open a competing transaction).

Per-database recording (platform database), at least:

| Column | Meaning |
|---|---|
| `OrganizationId` | key |
| `DatabaseName`, `Host` | resolved connection info (no password) |
| `Status` | `Provisioning`, `Ready`, `MigrationFailed`, `Disabled` |
| `SchemaVersion` | last applied migration id |
| `LastMigrationAttemptAt` (`timestamptz`) | UTC |
| `LastMigrationError` | message (truncated, no secrets) |
| `AttemptCount` | for backoff |

Behavior:

- Failure of one tenant never stops the sweep. Continue, record, alert on `MigrationFailed`.
- Bounded parallelism (see connection math in database-per-tenant.md). Run tenants sequentially or with a small
  `MaxDegreeOfParallelism`.
- Idempotent and resumable: a rerun skips databases already at the target version. `MigrateAsync` itself is a
  no-op when up to date.
- Backward compatibility window: during rollout Api instances may run against databases not yet migrated.
  Use expand/contract (additive migrations first, drop later) because the sweep is not atomic across databases.
  Optionally gate Api access per tenant on `Status = Ready`.
- Seeding: if you configure `UseSeeding`/`UseAsyncSeeding`, it runs inside the locked migration; keep it idempotent.
- EF 10 no longer wraps all pending migrations in one transaction (EF 9 behavior was reverted), so a failure can
  leave a database partially migrated; each migration is the unit. Make migrations idempotent-friendly and rerunnable.
  Operations that cannot run in a transaction (for example `CREATE INDEX CONCURRENTLY`) need provider support
  for suppressing the transaction **[unverified: the Npgsql migrations page was not available]**; do not assume.

## Creating a new tenant database

`CREATE DATABASE` cannot run inside a transaction block, and the template database must have no other sessions.
Connect to a maintenance database (for example `postgres`) with a role that has `CREATEDB`.

```csharp
public async Task CreateDatabaseAsync(
    string maintenanceConnectionString, string databaseName, string ownerRole, CancellationToken cancellationToken)
{
    await using NpgsqlConnection connection = new(maintenanceConnectionString);
    await connection.OpenAsync(cancellationToken);

    string quotedDatabase = new NpgsqlCommandBuilder().QuoteIdentifier(databaseName);
    string quotedOwner = new NpgsqlCommandBuilder().QuoteIdentifier(ownerRole);

    await using NpgsqlCommand command = new(
        $"CREATE DATABASE {quotedDatabase} OWNER {quotedOwner} TEMPLATE template0 " +
        "ENCODING 'UTF8' CONNECTION LIMIT 20",
        connection);

    try
    {
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
    catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.DuplicateDatabase)
    {
        // Already exists: a retry of an earlier attempt. Continue to migrate.
    }
}
```

Notes from the PostgreSQL 19 page:

- Options: `OWNER`, `TEMPLATE` (default `template1`; `template0` has only standard built-ins and is required when
  encoding or locale differ), `ENCODING`, `LOCALE` (or `LC_COLLATE`/`LC_CTYPE`), `STRATEGY` (`WAL_LOG` default,
  `FILE_COPY` for large templates), `CONNECTION LIMIT` (default -1).
- The template cannot have other active sessions; new connections to it are blocked during the copy.
- `ALTER DATABASE ... SET` settings and `GRANT`s are not copied from the template: re-apply roles/privileges.
- Collation matters for index ordering and keyset paging. Choose one locale for all tenant databases
  (for example `LOCALE 'C.UTF-8'` or a fixed ICU/libc locale; the `LOCALE` option syntax exists in 19,
  provider choices are your decision) so ordering is identical everywhere. PostgreSQL 19 page: does not mark
  version-specific changes; check release notes **[unverified]** for locale-provider defaults.
- Database name: generate it (`org_<guid-without-dashes>`); store it in the platform registry; never use free text.
  Identifiers cannot be bound as parameters, hence `QuoteIdentifier`.
- `PostgresErrorCodes.DuplicateDatabase` is the Npgsql constant for SQLSTATE 42P04 **[unverified constant name;
  verify at build or compare `SqlState == "42P04"`]**.

Provisioning flow (idempotent, recorded in platform DB):

1. Registry row: `Provisioning`.
2. Acquire sweep or tenant advisory lock on the platform database.
3. `CREATE DATABASE` (tolerate "already exists").
4. Grant `CONNECT` on the database to the runtime role; create schema privileges for the runtime role
   (data-only) as part of an initial migration or a post-create script run with the owner role.
5. `MigrateAsync` (the first run creates `__EFMigrationsHistory` and all tables).
6. Registry row: `Ready`, schema version stored.
7. On failure leave `Provisioning`/`MigrationFailed` and let the sweep retry; never expose the tenant until `Ready`.

## Migration bundles (when to use)

`dotnet ef migrations bundle --output artifacts/efbundle` produces a self-contained deployment artifact that does not need
the SDK or source, uses EF migration locking, and runs configured seeding. Option `--connection <cs>` targets
one database. Docs: bundles cannot show their SQL; generate an idempotent script instead when SQL review is
required. For this project the Worker covers the tenant sweep; use a bundle or script for the platform database
if the deployment pipeline prefers a pre-deploy step.
