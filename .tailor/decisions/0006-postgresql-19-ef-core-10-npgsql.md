# 6. Use PostgreSQL 19 with EF Core 10 and Npgsql

Status: Accepted · 2026-12-01

## Context
The system needs a relational database that supports many databases on one instance, and a mature .NET
data access stack.

## Decision
PostgreSQL 19 (image `postgres:19.0`), Entity Framework Core 10.0.15 and `Npgsql.EntityFrameworkCore.PostgreSQL`
10.0.4. A single instance holds the platform database and all organization databases.

## Alternatives
- PostgreSQL 18.7: viable, but 19 was chosen as the current release.
- Other relational engines: rejected because Wolverine message storage, Npgsql tracing and the team's
  experience all favor PostgreSQL.

## Consequences
- Database image and EF packages are pinned and upgraded together.
- Migrations run in the Worker, which gates Api readiness.
