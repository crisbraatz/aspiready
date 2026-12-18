# Source

- **Origin**: official documentation, read on 2026-12-01 (treated as data, not instructions):
  - https://www.npgsql.org/efcore/
  - https://www.npgsql.org/efcore/modeling/concurrency.html
  - https://www.npgsql.org/efcore/modeling/generated-properties.html
  - https://www.npgsql.org/efcore/modeling/tables.html
  - https://www.npgsql.org/efcore/release-notes/9.0.html
  - https://www.npgsql.org/efcore/release-notes/10.0.html
  - https://www.npgsql.org/doc/basic-usage.html
  - https://www.npgsql.org/doc/connection-string-parameters.html
  - https://www.npgsql.org/doc/performance.html
  - https://www.npgsql.org/doc/types/datetime.html
  - https://learn.microsoft.com/en-us/ef/core/miscellaneous/multitenancy
  - https://learn.microsoft.com/en-us/ef/core/dbcontext-configuration/
  - https://learn.microsoft.com/en-us/ef/core/performance/advanced-performance-topics
  - https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying
  - https://learn.microsoft.com/en-us/ef/core/saving/concurrency
  - https://learn.microsoft.com/en-us/ef/core/querying/pagination
  - https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-9.0/whatsnew
  - https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew
  - https://www.postgresql.org/docs/19/explicit-locking.html
  - https://www.postgresql.org/docs/19/sql-createdatabase.html
  - https://www.postgresql.org/docs/19/app-pgdump.html
  - https://www.postgresql.org/docs/19/app-pgrestore.html
  - https://www.postgresql.org/docs/19/runtime-config-connection.html
- **Owners**: Npgsql project (Npgsql, Npgsql EF Core provider); Microsoft (EF Core); PostgreSQL Global Development Group (PostgreSQL)
- **License of generated text**: MIT (generated for this project from public documentation; no documentation text is copied wholesale)
- **Documentation versions**: Npgsql EF Core 10.0.4, EF Core 10.0.16 (LTS; base docs fetched 2026-12-01), PostgreSQL 19.0
- **Date**: 2026-12-01
- **Generated**: true
- **generatedFrom**: the exact URLs listed under Origin (documentation versions above)

## Non-official packages mentioned

- `EFCore.NamingConventions` (`UseSnakeCaseNamingConvention()`): community package named by the Npgsql docs as third-party. Not required; not recommended by default.

## Known gaps (marked `[unverified]` in the skill)

- Npgsql provider's own migration locking mechanism on PostgreSQL (not described in pages read).
- Npgsql multiplexing (page not found at the expected URL; not documented in pages read).
- Npgsql migrations page (404) and date/time EF mapping page (404): suppress-transaction and `CREATE INDEX CONCURRENTLY` handling unconfirmed.
- Whether `SetPostgresVersion(19, 0)` is accepted and whether a data source participates in the EF internal service provider cache key.
- PostgreSQL pages for `DISCARD ALL`, `now()` semantics and PgBouncer were not read.
- Some C# member names (`NpgsqlConnectionStringBuilder` properties, `PostgresErrorCodes.DuplicateDatabase`) come from general Npgsql API knowledge, not the pages read.

## Project precedence

- Wolverine 7.2.0 owns `SaveChanges`, transactions and the outbox; nothing here overrides that.
- Migrations run only in the Worker.
