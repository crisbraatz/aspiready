# Database per tenant with EF Core 10 and Npgsql

Sources: EF Core multi-tenancy https://learn.microsoft.com/en-us/ef/core/miscellaneous/multitenancy ;
DbContext lifetime https://learn.microsoft.com/en-us/ef/core/dbcontext-configuration/ ;
advanced performance https://learn.microsoft.com/en-us/ef/core/performance/advanced-performance-topics ;
Npgsql basic usage https://www.npgsql.org/doc/basic-usage.html ;
connection string parameters https://www.npgsql.org/doc/connection-string-parameters.html ;
EF Core provider index https://www.npgsql.org/efcore/ ;
PostgreSQL connections https://www.postgresql.org/docs/19/runtime-config-connection.html .

## What the official EF guidance says

- Approaches: discriminator column (global query filter), database per tenant (configuration only), schema per
  tenant (not supported by EF Core). For database per tenant, "switching to the right database is as simple as
  providing the correct connection string".
- The EF page calls its samples "working practices", not best practices, and its sample resolves the tenant in
  the `DbContext` through an injected tenant service and `OnConfiguring`.
- Options are cached at the lifetime of the registration. If the tenant can change during the lifetime, the
  registration must be re-evaluated:

| Scenario | Single database | Multiple databases |
|---|---|---|
| User stays in one tenant | Scoped | Scoped |
| User can switch tenants | Scoped | Transient |

- `AddDbContextFactory` registers a singleton factory by default. The factory caches configuration with the
  same lifetime, so with a per-tenant connection string the factory must be `Scoped` (or `Transient`). Pass
  `ServiceLifetime.Scoped` as the second argument.
- Creating a `DbContext` per operation is cheap; consider pooling only when measured to matter.

## Why OrganizationDbContext must not be pooled

The pooling page: a pooled context is effectively a singleton reused across requests, and `OnConfiguring` is
invoked only once, when the instance is first created, so it "cannot be used to set state which needs to vary".
The documented workaround for per-request state (tenant id) is a scoped wrapper factory that assigns a property
on the pooled instance. That works for a discriminator tenant id, but a connection string (and its data
source) is fixed at instance creation, so a pooled context cannot hop between databases. **[inference from the
docs]** A pool per tenant would also multiply instance pools by hundreds of databases.

Decision for this project:

| Context | Registration | Why |
|---|---|---|
| `PlatformDbContext` | `AddDbContextPool` (fixed connection) | Optional optimization, one database |
| `OrganizationDbContext` | custom scoped `IDbContextFactory<T>` that builds options with the tenant's data source | Connection varies per request or message |

At ~50 req/s the context creation overhead is negligible (EF docs benchmark: ~0.35 ms vs ~0.7 ms per
operation including the query). Do not pool.

## Tenant data source registry

Resolve the connection per request or message from the platform registry (organization id to host, database
name, credentials reference). Keep one `NpgsqlDataSource` per database for the process lifetime.

```csharp
namespace Core.Persistence;

public interface ITenantDataSources
{
    NpgsqlDataSource Get(Guid organizationId);
}

public sealed class TenantDataSources(
    ITenantConnectionCatalog catalog,
    ILoggerFactory loggerFactory) : ITenantDataSources, IAsyncDisposable
{
    private readonly ConcurrentDictionary<Guid, Lazy<NpgsqlDataSource>> _dataSources = new();

    public NpgsqlDataSource Get(Guid organizationId)
    {
        Lazy<NpgsqlDataSource> lazy = _dataSources.GetOrAdd(
            organizationId,
            id => new Lazy<NpgsqlDataSource>(() => Build(id)));
        return lazy.Value;
    }

    private NpgsqlDataSource Build(Guid organizationId)
    {
        NpgsqlConnectionStringBuilder csb = new(catalog.GetConnectionString(organizationId))
        {
            MaxPoolSize = 5,
            MinPoolSize = 0,
            ConnectionIdleLifetime = 60,
            ApplicationName = "aspiready",
        };
        NpgsqlDataSourceBuilder builder = new(csb.ConnectionString);
        builder.UseLoggerFactory(loggerFactory);
        return builder.Build();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (Lazy<NpgsqlDataSource> lazy in _dataSources.Values)
        {
            if (lazy.IsValueCreated)
            {
                await lazy.Value.DisposeAsync();
            }
        }
    }
}
```

Notes:

- `GetConnectionString` is synchronous here for brevity; load the registry into memory (with a TTL or an
  invalidation message) so a request does not hit the platform database to find the tenant database.
- Connection string builder property names (`MaxPoolSize`, `MinPoolSize`, `ConnectionIdleLifetime`,
  `ApplicationName`) are Npgsql's `NpgsqlConnectionStringBuilder` members. The docs pages read list the
  keyword names (Maximum Pool Size, etc.), not the C# property names. **[unverified]** property names; if a
  name does not compile, set the keywords in the string instead.
- When a tenant is moved, renamed or its credentials rotate, remove its entry and dispose the old data source
  after in-flight work completes. Passwords: Npgsql offers `UsePeriodicPasswordProvider` on the data source
  builder for rotating passwords.
- Never build a data source per request: that fragments pooling (each data source is its own pool, per the
  Npgsql docs).
- Unbounded growth: a few hundred entries are fine. If tenants can be added without limit, evict idle data
  sources (dispose when idle for a long time).
- EF internal service providers: passing a different data source per context creates distinct options. EF caches
  an internal service provider per distinct options configuration and warns when many are created
  (`CoreEventId.ManyServiceProvidersCreatedWarning`). **[unverified in the pages read]** whether the data
  source participates in that cache key. Test with 25+ tenants in an integration test with warnings configured
  as errors; if it fires, switch to the alternative below.

Alternative (docs-aligned): a shared `DbContextOptions` with provider configured once, and the tenant
connection supplied per context via `UseNpgsql(connectionString)` in `OnConfiguring` as the EF multi-tenancy
sample does. This uses the pool Npgsql keeps per connection string and avoids managing data sources, at the
cost of less control (pool settings come from the connection string only). Prefer the data source registry
when the service provider warning does not fire.

## Context lifetime in Api and Worker

- Api: one tenant per request (resolved from the authenticated principal, never from a client-supplied header
  alone). Scoped factory; Wolverine's handler pipeline creates and saves the context.
- Worker: tenant per message. Create a DI scope per message; never share a context across messages or threads.
- Parallel work for several tenants: separate scope and context per tenant. `DbContext` is not thread-safe;
  concurrent use throws `InvalidOperationException` or corrupts state.
- Dispose contexts created by a factory (the DI container does not manage them).

## Connection limit math (one PostgreSQL instance, a few hundred tenant databases)

PostgreSQL `max_connections` defaults to 100 (initdb may choose lower), applies to the whole instance, and can only
be changed at server start. `superuser_reserved_connections` defaults to 3, `reserved_connections` to 0.
A `CONNECTION LIMIT` on `CREATE DATABASE` caps one database (default -1, enforced approximately, not for
superusers).

Let:

- T = number of tenant databases = 300 (reference upper bound)
- P = Maximum Pool Size per tenant data source
- I = number of application processes (Api replicas + Worker replicas)
- M = Minimum Pool Size = 0

Worst case by configuration: `I x T x P`. With the Npgsql default P = 100: 2 x 300 x 100 = 60,000, far above
`max_connections`. With P = 5: 2 x 300 x 5 = 3,000, still above the default. So the config bound alone is not
enough; rely on actual concurrency plus pruning.

Actual demand: concurrent connections about equals arrival rate x time connections are held. At 50 req/s and
~50 ms held per request, about 2.5 on average (the Little's-law estimate; peaks maybe 10 times that). The risk
is idle connections lingering across many pools: each pool retains idle connections for `Connection Idle
Lifetime` (default 300 s) before pruning (pruning check every 10 s), and never goes below Minimum Pool Size.
So the steady-state count is about the number of distinct tenants touched in the last idle-lifetime window,
times the connections each held.

Recommendations:

1. `Minimum Pool Size=0`, `Connection Idle Lifetime=30..60` for tenant data sources.
2. `Maximum Pool Size=3..5` for tenant data sources; Api request concurrency per tenant rarely exceeds that.
3. Size `max_connections` for: peak active (tens) + idle retained (up to touched tenants x 1, so up to
   ~300 per process in the worst case with 300 active tenants within a minute) + Worker migration sessions +
   admin/backup (`pg_dump -j N` opens N+1) + reserved. For the reference volume, `max_connections = 400..600`
   is a defensible start; measure `pg_stat_activity`. Higher values allocate more shared memory (PostgreSQL docs).
4. Alternatively keep P small and place an external pooler in front **[unverified]**: the Npgsql pages read
   do not cover PgBouncer. If you add one, session-level advisory locks (see migrations.md) and prepared
   statements need transaction-mode-aware handling; check the pooler's docs.
5. Platform database: its own data source with a modest pool (for example Maximum Pool Size 10) and a role
   limited via `CONNECTION LIMIT`.
6. Consider `CONNECTION LIMIT` per tenant database (and per role with `ALTER ROLE ... CONNECTION LIMIT`) so one
   noisy tenant cannot take the instance.
7. Migration runs open extra connections (advisory lock connection plus EF's connection): limit Worker
   migration concurrency (for example 4 databases at a time) so the sweep cannot starve the Api.

Monitor: `SELECT datname, count(*) FROM pg_stat_activity GROUP BY datname;`

## Security

- The tenant must come from authentication/authorization data, never from a query string alone (the EF sample
  itself warns that a client-chosen tenant lets a client impersonate any tenant).
- Credentials per tenant: prefer one low-privilege role per environment with `CONNECT` only on tenant databases it
  needs, or per-tenant roles if isolation requires it. Schema changes use a separate owner role.
- Do not log connection strings (they contain the password).
