---
name: postgresql-efcore-npgsql
description: Use when writing or reviewing EF Core 10 code with the Npgsql provider on PostgreSQL 19 - database-per-tenant connection resolution (PlatformDbContext plus one OrganizationDbContext model for every organization database), NpgsqlDataSource and pool sizing, migrations across many databases (Worker only, locking, creating a tenant database), optimistic concurrency with xmin and ETag/If-Match (HTTP 412), keyset paging, UUID v7 identifiers, timestamptz and UTC time, naming, and pg_dump/pg_restore backup per database.
---

# PostgreSQL + EF Core 10 + Npgsql (database per tenant)

Generated from official documentation (see `SOURCE.md`). Versions: Npgsql EF Core provider 10.0.4, EF Core 10.0.16 (LTS),
PostgreSQL 19.0, .NET 10 / C# 14. Items marked **[unverified]** were not confirmed in the official pages read;
verify before relying on them.

## Project shape

| Piece | Rule |
|---|---|
| `PlatformDbContext` | One fixed database (registry of organizations, connection info, migration state). Fixed connection string, so `AddDbContextPool` is allowed. |
| `OrganizationDbContext` | One model, many databases (one per organization). The connection changes per request or message, so it is never pooled; create it from a factory. |
| Transactions and `SaveChanges` | Owned by Wolverine (transactions, outbox). Do not open `BeginTransaction`, wrap `SaveChanges` in `TransactionScope`, or call `SaveChanges` from handlers when Wolverine does it. |
| Migrations | Single lineage in Core. Applied only by the Worker. Never in Api startup. |
| Volume reference | Up to 100,000 accounts, 100 organizations, 200 req/s peak (org pool size 3, PostgreSQL `max_connections=800`, ADR 0028). Optimize for correctness and bounded connection counts. |

## Rules (do / do not)

1. One `NpgsqlDataSource` per tenant database, cached in a singleton registry, disposed at shutdown. Never `new NpgsqlConnection(cs)` per call in hot paths. See `references/database-per-tenant.md`.
2. Always set `Maximum Pool Size` explicitly and small for tenant data sources. The default is 100 per pool; hundreds of pools would exceed `max_connections` (default 100). Do the math in `references/database-per-tenant.md`.
3. `OrganizationDbContext` is created per unit of work from a custom `IDbContextFactory<OrganizationDbContext>` that knows the tenant. Never use `AddDbContextPool` or a singleton factory for it: `OnConfiguring` and options run once per pooled instance, so they cannot carry a per-tenant connection.
4. DbContext is not thread-safe: one instance per unit of work, await every call immediately, dispose it.
5. Migrate with `Database.MigrateAsync()` in the Worker, behind a PostgreSQL advisory lock, recording per-database result. Never wrap `MigrateAsync` in an explicit transaction (unsupported). Never call `EnsureCreatedAsync` (breaks migrations). See `references/migrations.md`.
6. New tenant database: `CREATE DATABASE` outside any transaction, then migrate. See `references/migrations.md`.
7. Concurrency token: `xmin` mapped as `uint` row version on every aggregate exposed with ETags. `DbUpdateConcurrencyException` becomes HTTP 412. See `references/concurrency-etags.md`.
8. Identifiers: `Guid` keys use UUID v7 (provider default since 9.0). Time: `timestamptz` with UTC only; use `TimeProvider`. See `references/identifiers-time.md`.
9. Paging: keyset (seek) paging with a unique, indexed ordering. Offset only for small, admin-style lists. See `references/naming-indexing-paging.md`.
10. Backup: `pg_dump -Fc` per database plus `pg_dumpall --globals-only`. See `references/backup-restore.md`.
11. Never put secrets or tenant connection strings in source control or logs. Keep `Include Error Detail` off outside development (it can expose data in exceptions).
12. Raw SQL: use `FromSql`/`ExecuteSql` (interpolated, parameterized). `FromSqlRaw` with concatenation is a SQL injection risk (EF 10 analyzer warns). Identifiers (database names) cannot be parameters: quote with `NpgsqlCommandBuilder.QuoteIdentifier` and generate them yourself, never from user input.

## Setup snippets

### Package and provider options

```csharp
// Npgsql.EntityFrameworkCore.PostgreSQL 10.0.x (NuGet). Pin the exact version.
// Fixed-connection platform context (pooling is fine here).
builder.Services.AddDbContextPool<PlatformDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("Platform"),
        npgsql => npgsql.SetPostgresVersion(19, 0)));
```

`SetPostgresVersion` limits generated SQL to features of that version. The docs show `SetPostgresVersion(18, 0)`
enabling `Guid.CreateVersion7()` translation to `uuidv7()`; whether 19 is accepted as a value is **[unverified]**
(it is a version number, so expected to work; check on first build).

Since provider 9.0, `UseNpgsql(...)` is the single configuration point: it builds the `NpgsqlDataSource`
internally, and `ConfigureDataSource` exposes the data source builder. Do not vary configuration inside
`ConfigureDataSource` (EF may reuse the wrong data source). When the ADO.NET configuration differs, create the
`NpgsqlDataSource` yourself and pass it to `UseNpgsql(dataSource, ...)`. This is exactly the per-tenant case.

### Tenant context factory (shape)

```csharp
namespace Core.Persistence;

public sealed class OrganizationDbContextFactory(
    ITenantDataSources dataSources,
    ITenantContext tenant) : IDbContextFactory<OrganizationDbContext>
{
    public OrganizationDbContext CreateDbContext()
    {
        NpgsqlDataSource dataSource = dataSources.Get(tenant.OrganizationId);

        DbContextOptions<OrganizationDbContext> options =
            new DbContextOptionsBuilder<OrganizationDbContext>()
                .UseNpgsql(dataSource, npgsql => npgsql.SetPostgresVersion(19, 0))
                .Options;

        return new OrganizationDbContext(options);
    }
}
```

Register it `Scoped` (the EF multi-tenancy page: the factory default is singleton and caches configuration;
with a connection string per tenant the lifetime must not be singleton). In a Worker, resolve tenant per
message and create a scope per message. How Wolverine supplies the tenant and the `DbContext` to handlers
is outside this skill (see the Wolverine skill); the rule here is that the connection comes from the tenant
registry, never from a static configuration value. Full design: `references/database-per-tenant.md`.

## Connection string baseline

```text
Host=db;Port=5432;Database=org_0f3a...;Username=app_rw;Password=<from secret store>;
Maximum Pool Size=5;Minimum Pool Size=0;Connection Idle Lifetime=60;Timeout=15;Command Timeout=30;
Application Name=aspiready-api
```

Defaults from the Npgsql docs: Pooling true; Minimum Pool Size 0; Maximum Pool Size 100; Connection Idle Lifetime
300 s; Connection Pruning Interval 10 s; Connection Lifetime 3600 s (since Npgsql 9.0); Timeout 15 s;
Command Timeout 30 s; No Reset On Close false; Max Auto Prepare 0 (auto-prepare off); Include Error Detail false.
`Application Name` is sent to the server (visible in `pg_stat_activity`), set it per process role (Api, Worker).

Multiplexing: the Npgsql pages read (connection string parameters, basic usage, performance) do not document it.
Do not enable it. **[unverified]** whether current Npgsql still offers it.

## Data source builder

```csharp
NpgsqlDataSourceBuilder builder = new(connectionString);
builder.UseLoggerFactory(loggerFactory);
NpgsqlDataSource dataSource = builder.Build(); // await using / DisposeAsync at shutdown
```

Docs: build a single data source per database and use it throughout the application; data sources are thread-safe and
usually correspond to one connection pool. Connections must be disposed promptly (leaks exhaust the pool).
EF opens connections right before an operation and closes them right after, returning them to the pool, so
EF DbContext lifetime does not pin connections. DbContext pooling and connection pooling are independent.

## Optimistic concurrency (summary)

```csharp
public abstract class VersionedEntity
{
    public uint Version { get; set; } // PostgreSQL xmin system column
}

modelBuilder.Entity<Account>().Property(a => a.Version).IsRowVersion(); // or [Timestamp] uint
```

Details, ETag format and the 412 mapping: `references/concurrency-etags.md`.
Note the Npgsql docs say serialization failures (40001) and deadlocks (40P01) become `DbUpdateConcurrencyException`
from provider version 11.0; on 10.x they remain `PostgresException`, handle them separately if you use
Repeatable Read or Serializable.

## Identifiers and time (summary)

- Keys: `Guid`, client-generated UUID v7 by default (provider 9.0+). Do not configure `uuid_generate_v4()`.
- `DateTimeOffset` with offset zero (or `DateTime` with `Kind = Utc`) maps to `timestamptz`. Non-UTC `DateTime` written to `timestamptz` throws.
- Never set `AppContext` switch `Npgsql.EnableLegacyTimestampBehavior`.
- Inject `TimeProvider`; never call `DateTime.UtcNow` in domain code.

## Migrations (summary)

- Single migration lineage on `OrganizationDbContext`, all organization databases at the same version.
- Worker iterates organizations from the platform registry; per database: advisory lock, `MigrateAsync`, record version or failure.
- CI gate: `dotnet ef migrations has-pending-model-changes` (EF 9+: `Migrate` throws on pending model changes).
- Separate roles: schema owner role for the Worker, data-only role for the Api (EF docs: deployment identity differs from runtime identity).

## Paging (summary)

Keyset paging over `(created_at, id)` or another unique key; opaque cursor; matching composite index; always a
fully unique `ORDER BY` (relational databases apply no default ordering). Row-value comparison is not expressible
in LINQ (dotnet/efcore#26822), use the expanded OR form. Details: `references/naming-indexing-paging.md`.

## Naming

EFCore.NamingConventions (`UseSnakeCaseNamingConvention()`) is a **third-party, non-official package** (the Npgsql
docs say it is not part of EF or the provider and can lag behind). Decision and alternatives:
`references/naming-indexing-paging.md`.

## Backup (summary)

Per database: `pg_dump -Fc -f org_x.dump org_x`; cluster roles: `pg_dumpall --globals-only`; restore with
`pg_restore --create -d postgres`. `pg_dump` is consistent per database only, not across databases.
Details: `references/backup-restore.md`.

## EF Core 10 notes relevant here

- EF 10 is LTS (released November 2025, supported until November 10, 2028); requires .NET 10.
- Parameterized collections (`ids.Contains(x.Id)`) translate to per-value parameters padded in groups; use `EF.Constant(...)` only deliberately.
- Named query filters exist (`HasQueryFilter("name", ...)`, `IgnoreQueryFilters([...])`). Database-per-tenant needs no tenant discriminator filter; if you add soft delete, use a named filter.
- EF 10 stopped spanning all migrations with one transaction (reverted the EF 9 change).
- `ExecuteUpdateAsync` accepts a plain lambda, which makes conditional bulk updates simple. Bulk operations bypass the change tracker and `xmin` checks; they do not check concurrency tokens unless you add the condition yourself.
- Compiled models (`dotnet ef dbcontext optimize`): only for slow startup with very large models. Limitations: no global query filters, no lazy-loading or change-tracking proxies, regenerate on any model change. Not worth it for this project size.
- `AddInterceptors`/`SaveChanges` interceptors exist (EF docs: `logging-events-diagnostics/interceptors`). Wolverine owns `SaveChanges`; do not use interceptors to alter transaction behavior. Interceptors are fine for auditing columns, but prefer explicit domain code and `TimeProvider`.

## Review checklist

- [ ] No `AddDbContextPool` / singleton factory for `OrganizationDbContext`.
- [ ] Every tenant `NpgsqlDataSource` has an explicit small `Maximum Pool Size` and is disposed at shutdown.
- [ ] No `Migrate*` or `EnsureCreated*` call in Api code.
- [ ] No explicit transaction around `MigrateAsync`; no second transaction scope around Wolverine-managed `SaveChanges`.
- [ ] ETag endpoints: `If-Match` required for writes, 412 on conflict, 428 when the header is missing (policy choice).
- [ ] Time: no `DateTime.Now`/`UtcNow`, no `Kind = Unspecified` into `timestamptz`.
- [ ] Paging: unique tiebreaker column in `OrderBy`, supporting index exists.
- [ ] Connection strings and passwords never logged; `Include Error Detail` off in production.

## References

- [Npgsql EF Core Provider Documentation](https://www.npgsql.org/efcore/) — Version: Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4 — Verified: 2026-12-01
- [Npgsql ADO.NET Documentation (Connection Strings & Performance)](https://www.npgsql.org/doc/connection-string-parameters.html) — Version: Npgsql 10.0.4 — Verified: 2026-12-01
- [Microsoft Learn — EF Core 10 (Multi-tenancy, Migrations, Concurrency, Pagination)](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew) — Version: EF Core 10.0.16 (LTS) — Verified: 2026-12-01
- [PostgreSQL 19 Documentation (Locking, `CREATE DATABASE`, `pg_dump`, `pg_restore`)](https://www.postgresql.org/docs/19/explicit-locking.html) — Version: PostgreSQL 19.0 — Verified: 2026-12-01
- Local references: `references/database-per-tenant.md`, `references/migrations.md`, `references/concurrency-etags.md`, `references/identifiers-time.md`, `references/naming-indexing-paging.md`, `references/backup-restore.md`, `SOURCE.md`.
