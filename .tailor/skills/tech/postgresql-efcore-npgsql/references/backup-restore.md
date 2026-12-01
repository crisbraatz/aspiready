# Backup and restore (database per tenant)

Sources: pg_dump https://www.postgresql.org/docs/19/app-pgdump.html ;
pg_restore https://www.postgresql.org/docs/19/app-pgrestore.html ;
CREATE DATABASE https://www.postgresql.org/docs/19/sql-createdatabase.html ;
connection settings https://www.postgresql.org/docs/19/runtime-config-connection.html .

## What pg_dump gives you

- Exports one database as a consistent snapshot while it is in use; it does not block readers or writers.
- Does not dump roles or tablespaces (cluster-wide). Dump them separately: `pg_dumpall --globals-only > globals.sql`.
- PostgreSQL docs state `pg_dump` is generally not the right tool for regular production backups except simple cases;
  they point to the backup chapter (continuous archiving / point-in-time recovery, physical backups). For this project
  scale, nightly logical dumps are a reasonable baseline plus WAL archiving or managed PITR where the host offers it
  **[PITR choice is an operations decision, not covered by this skill]**.

Formats:

| Option | Format | Notes |
|---|---|---|
| `-Fp` | plain SQL | restore with `psql` |
| `-Fc` | custom, compressed | selective and reordered restore with `pg_restore`; recommended per tenant |
| `-Fd` | directory | only format with parallel dump (`-j N`, opens N+1 connections) |
| `-Ft` | tar | uncompressed; no reordering of table data on restore |

Compression: `-Z gzip|lz4|zstd|none[:level=N]` (for example `-Z zstd:level=9`); custom and directory default to gzip.

## Per-tenant backup

```bash
# one dump per organization database (custom format)
pg_dump --host "$PGHOST" --username "$BACKUP_ROLE" --format=custom --no-owner \
        --file "org_0f3a.dump" "org_0f3a"

# cluster roles (once per run)
pg_dumpall --host "$PGHOST" --username "$SUPERUSER_OR_BACKUP_ROLE" --globals-only > globals.sql

# platform registry database
pg_dump --host "$PGHOST" --username "$BACKUP_ROLE" --format=custom --file platform.dump platform
```

Practices:

- Credentials via `PGPASSFILE`/`PGPASSWORD` from the secret store, not command-line arguments (visible in process lists).
- Enumerate databases from the platform registry (or `SELECT datname FROM pg_database WHERE datallowconn AND NOT datistemplate`)
  and loop with a small parallelism; each `pg_dump` is one connection (plus workers with `-j`). Count them in the
  connection budget (see database-per-tenant.md).
- Encrypt dumps at rest, restrict access, and keep dumps out of the repository. Dumps contain personal data:
  apply retention and deletion rules (when an organization is deleted its dumps expire on a schedule).
- `--no-owner` / `--no-acl` omit ownership and grants so any user can restore; omit both flags if you need to
  preserve ownership and restore as a superuser with the same roles present.
- Verify backups: restore periodically to a scratch instance and run a query smoke test.

## Consistency notes

- A dump is consistent within one database only. Cross-database consistency (registry in the platform database versus
  tenant databases, or outbox/inbox rows referencing other databases) is not guaranteed by `pg_dump`. Take the platform dump
  and tenant dumps close together and design restore to reconcile: after restore, rerun the migration sweep and the
  platform/tenant registry consistency checks.
- Wolverine outbox/inbox tables live in the tenant or platform database that Wolverine is configured for: they are
  restored with that database, so messages in flight at backup time may be re-sent or lost across the restore
  point. Handlers must be idempotent **[Wolverine behavior: see the Wolverine skill]**.
- `xmin` values are not preserved by a dump/restore cycle, so ETags issued before a restore stop matching
  (clients get 412 and refetch) **[inference]**.
- Parallel dump workers share a synchronized snapshot (the same data view); a conflicting exclusive lock (for example
  from DDL such as a migration) can make the dump abort. Avoid running the migration sweep during backups, or
  coordinate with an advisory lock.

## Restore

```bash
# restore into a new database (name must not exist), as a role with CREATEDB
createdb --template=template0 --owner=app_owner org_0f3a_restored
pg_restore --host "$PGHOST" --username "$RESTORE_ROLE" --dbname org_0f3a_restored \
           --no-owner --exit-on-error org_0f3a.dump

# restore recreating the database from the archive name (replaces an existing one with --clean)
pg_restore --create --clean --if-exists --dbname postgres org_0f3a.dump
```

Key options (pg_restore 19):

- `-d`/`--dbname`: target connection; with `--create`, `-d` is only used for the initial `DROP`/`CREATE DATABASE`
  (connect to `postgres`) and data goes to the archive's database name.
- `--clean --if-exists`: drop objects first, suppress "does not exist" errors (`--if-exists` requires `--clean`).
- `-j N`: parallel load, index and constraint creation; requires custom or directory format and a real file (not
  a pipe); cannot be combined with `--single-transaction`.
- `-1`/`--single-transaction`: all or nothing; implies `--exit-on-error`; cannot be combined with `--create` or `-j`.
  `--transaction-size=N` is a middle ground for big databases.
- `-e`/`--exit-on-error`: stop at the first error (default is to continue and report the error count).
- `-l` then `-L list`: list the table of contents, edit, restore only selected items.
- `-O`: skip ownership statements.
- Roles referenced by the dump must exist before restore, otherwise ownership/grant statements fail unless you
  use `-O` and `-x` (restore `globals.sql` first on a fresh cluster).

Restoring one tenant:

1. Put the organization in a maintenance state in the platform registry (`Disabled`/`Restoring`) so the Api and
   Worker stop using it; dispose its cached `NpgsqlDataSource` (see database-per-tenant.md) and make sure no sessions
   remain (`pg_stat_activity`).
2. Restore under a new database name, verify, then switch the registry to the new name (a rename is also possible with
   `ALTER DATABASE ... RENAME TO`, which requires no active sessions on it).
3. Run the migration sweep for that tenant (the dump may be at an older schema version than the code).
4. Set the registry back to `Ready`.

Restoring the whole cluster: roles first (`psql -f globals.sql`), then platform database, then tenant databases
in parallel with bounded concurrency; `max_connections` must cover the parallel jobs. After restore, recompute planner
statistics (`ANALYZE`) **[standard practice, not covered in the pages read]**.

## Disk and time estimates

At ~10k accounts across a few hundred databases the data volume is small; dumps are quick. The cost is per-database
overhead (connection, schema, extensions). Run backup sweeps off-peak with bounded parallelism.
