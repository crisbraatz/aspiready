# Naming, indexing and paging

Sources: Npgsql tables https://www.npgsql.org/efcore/modeling/tables.html ;
EF Core pagination https://learn.microsoft.com/en-us/ef/core/querying/pagination ;
EF Core indexes https://learn.microsoft.com/en-us/ef/core/modeling/indexes ;
EF Core 10 what's new https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew .

## Naming

- By default EF names tables and columns after .NET class and property names (PascalCase). PostgreSQL folds unquoted
  identifiers to lowercase, so the provider quotes identifiers with uppercase letters: SQL written by hand
  must quote them (`"Accounts"."Name"`), which is why many teams prefer snake_case.
- The Npgsql docs point to **EFCore.NamingConventions** (`UseSnakeCaseNamingConvention()` after `UseNpgsql(...)`) and
  state it is **third-party, not part of EF or the Npgsql provider, and sometimes lags behind in support**.
  This is a non-official package. Its current version and EF Core 10 compatibility were not verified here.
- Npgsql's own name translation (official): `NpgsqlSnakeCaseNameTranslator` is the default for PostgreSQL enum and
  composite type names (for example `SomeType` becomes `some_type`).

Project decision:

1. Default: keep EF's default names (PascalCase, quoted) and write hand-written SQL with quoted identifiers.
   Zero extra dependencies; correct with the official stack only.
2. If snake_case is required (for example for DBAs or reporting tools): either
   - add `EFCore.NamingConventions` only after the supply-chain vetting step (pin exact version, confirm an EF Core 10
     compatible release, record it in `SOURCE.md` of the project), or
   - configure explicitly with `ToTable("accounts")` and `HasColumnName("created_at")` per entity (official API,
     verbose but fully supported). Do not invent custom conventions without reading EF's convention docs.
3. Whichever is chosen, decide once before the first migration: renaming later is a migration with data
   impact in every tenant database. Migrations generate renames as drop + add when EF cannot detect them;
   review them.
4. Schema: tenant databases use the default `public` schema (database-per-tenant has no schema discrimination;
   EF does not support schema-per-tenant). Platform database: its own database, same rules.

## Indexes

```csharp
builder.HasIndex(a => new { a.OrganizationUnitId, a.CreatedAt, a.Id });
builder.HasIndex(a => a.ExternalReference).IsUnique();
```

- Index to match the paging order, in the same column order. For descending order define it as descending
  (`IsDescending(...)` in EF's `HasIndex` API) **[API shape per EF indexes docs; verify at build]**.
- Unique constraints back business rules (duplicate keys raise a provider exception, not
  `DbUpdateConcurrencyException`): catch `DbUpdateException` with inner `PostgresException.SqlState == "23505"`
  and map to HTTP 409.
- Partial indexes (`HasFilter`) and `INCLUDE` columns (`IncludeProperties`) exist in EF; use when a hot query filters
  on a subset (for example only active rows).
- `CREATE INDEX CONCURRENTLY` cannot run inside a transaction; EF migrations run in transactions per migration, so
  large online index builds on big tables need special handling **[unverified how Npgsql handles it, see migrations.md]**.
  At ~10k accounts total, plain index creation is fine.
- Collation: pick one database collation for all tenants (see migrations.md) so string ordering (and keyset
  cursors over strings) is identical everywhere. Prefer ordering by non-string keys for paging.

## Paging

EF docs: regardless of method, ordering must be fully unique. Relational databases apply no default order, not even
by primary key. Add the key as the last `ThenBy`.

### Offset paging (`Skip`/`Take`)

Simple, supports random page access, but the database processes all skipped rows and concurrent inserts or deletes
cause skipped or duplicated entries. Acceptable only for small bounded lists (admin screens, tens of pages).

```csharp
List<Account> page = await context.Accounts
    .OrderBy(a => a.CreatedAt)
    .ThenBy(a => a.Id)
    .Skip((pageNumber - 1) * pageSize)
    .Take(pageSize)
    .ToListAsync(cancellationToken);
```

### Keyset paging (default for API lists)

Recommended by the EF docs: remember the last row's key values and filter with `WHERE`. Supports next/previous but
not random access.

```csharp
public sealed record AccountCursor(DateTimeOffset CreatedAt, Guid Id);

public static async Task<(List<Account> Items, AccountCursor? Next)> GetPageAsync(
    OrganizationDbContext context, AccountCursor? after, int pageSize, CancellationToken cancellationToken)
{
    IQueryable<Account> query = context.Accounts.AsNoTracking();

    if (after is not null)
    {
        query = query.Where(a =>
            a.CreatedAt > after.CreatedAt
            || (a.CreatedAt == after.CreatedAt && a.Id.CompareTo(after.Id) > 0));
    }

    List<Account> items = await query
        .OrderBy(a => a.CreatedAt)
        .ThenBy(a => a.Id)
        .Take(pageSize + 1) // one extra row tells whether another page exists
        .ToListAsync(cancellationToken);

    bool hasMore = items.Count > pageSize;
    if (hasMore)
    {
        items.RemoveAt(items.Count - 1);
    }

    AccountCursor? next = hasMore ? new AccountCursor(items[^1].CreatedAt, items[^1].Id) : null;
    return (items, next);
}
```

Notes:

- EF docs: PostgreSQL row values `WHERE (created_at, id) > (@a, @b)` are simpler and faster but cannot be expressed in
  LINQ (dotnet/efcore#26822); use the expanded OR form, which still uses a composite btree index well.
- `Guid.CompareTo` in LINQ: translation of `Guid` comparison to PostgreSQL `uuid` ordering is supported by the
  provider **[unverified in pages read; if it fails to translate, order by a monotonic `bigint` or compare using
  `EF.Functions`-free alternatives]**. UUID v7 values are time-ordered, so `Id` alone can be the cursor when creation order
  is the desired order, which is the simplest keyset: `WHERE id > @lastId ORDER BY id`.
  Caveat: v7 order is by millisecond; ids generated within one millisecond on different servers are still ordered
  by random bits, which is consistent for paging (a total order) but not strictly creation order.
- Cursor: encode as opaque base64url of a versioned structure; validate when decoding; never trust it for
  authorization (tenant comes from the connection, not the cursor).
- Always cap `pageSize` (for example 100) server-side.
- Use `AsNoTracking()` for read-only pages.
- Total counts: `COUNT(*)` on large tables is expensive; offer it only when needed or approximate.
- Backward paging: reverse the comparison and ordering, then reverse results in memory.
- Do not use `Contains` over very large collections as a filter; EF 10 translates parameterized collections to one
  parameter per value (padded), and PostgreSQL limits parameters per statement (65535 in the protocol)
  **[protocol limit not from pages read]**.
