# Multi-tenancy: database per tenant (EF Core + PostgreSQL)

Sources: https://wolverinefx.net/guide/durability/efcore/multi-tenancy ,
/guide/durability/postgresql , /guide/handlers/multi-tenancy , /guide/http/multi-tenancy ,
/guide/durability/efcore/migrations , /guide/messaging/transports/rabbitmq/multi-tenancy ,
/guide/messaging/message-bus , /guide/durability/

## Model
One `DbContext` type is used across tenant databases. Wolverine keeps a separate transactional inbox and outbox
in the main (platform) database and in every tenant database, and starts a durability agent per tenant
database. A failing tenant database defers only that tenant's envelopes (`Durability.TenantWriteBrakeCycle`,
default 2 s); a main-store failure pauses the listener until a health probe succeeds.

## Registration
```csharp
builder.UseWolverine(opts =>
{
    opts.PersistMessagesWithPostgresql(platformConnectionString)
        .RegisterStaticTenants(tenants =>
        {
            tenants.Register("tenant1", tenant1ConnectionString);
        });

    opts.Services.AddDbContextWithWolverineManagedMultiTenancy<OrdersDbContext>(
        (builder, connectionString, _) =>
        {
            builder.UseNpgsql(connectionString.Value);
        },
        AutoCreate.CreateOrUpdate);
});
```
- `AddDbContextWithWolverineManagedMultiTenancy<T>` also has a `...ByDbDataSource` variant (PostgreSQL).
- An optional TenantId parameter can drive EF Core query filters.
- Static APIs: `RegisterStaticTenants`, `RegisterStaticTenantsByDataSource`, `RegisterStaticTenantsUsingNamedConnections`.
- With the tenanted builder Wolverine ensures each tenant database exists and applies schema migrations
  (migrations page). `EnsureDatabaseExistsAsync()` creates only the database catalog. The PostgreSQL page does
  NOT say tenant databases are created automatically; the migrations page says the tenanted builder ensures
  they exist. Conflict: verify with a test before relying on it.
- Outside handlers: `IDbContextOutboxFactory.CreateForTenantAsync<T>(tenantId)` then `DbContext`,
  `PublishAsync`, `SaveChangesAndFlushMessagesAsync()`.

## Can tenant databases be added at runtime?
**Partly documented, not end to end.**
- PostgreSQL page, "Master table tenancy": `PersistMessagesWithPostgresql(main).UseMasterTableTenancy(seed =>
  seed.Register("tenant1", cs))` keeps "tenant id to database connection string information" in a table in the
  main database (`wolverine_tenants`). The page says this is the option for adding tenants at runtime and that
  Wolverine "is able to activate additional durability agents for itself for any tenant databases added at
  runtime for tenancy modes that support dynamic discovery". The `seed` registrations are for local development.
- The same page says you can "plug in a custom implementation of `ITenantSource<string>` to manage tenant id to
  connection string assignments". No interface members and no sample are shown (UNVERIFIED shape).
- JasperFx runtime API: `IDynamicTenantSource<string>` with `AddTenantAsync`, `DisableTenantAsync`,
  `EnableTenantAsync`, `RemoveTenantAsync`; `host.AddWolverineManagedTenantsAsync<TDbContext>(ids...)` and
  `host.RemoveWolverineManagedTenantsAsync<TDbContext>(ids...)`. On the EF Core multi-tenancy page these appear
  only in the CONJOINED (shared database) section; the page gives no way to pass a connection string and says
  an empty connection string marks a shared-database tenant. Do not assume they create separate databases.
- The EF Core page does not combine `UseMasterTableTenancy` with `AddDbContextWithWolverineManagedMultiTenancy`
  in a sample (UNVERIFIED that the combination works; plausible since both use the tenant source).
- No polling interval for the tenant table is documented. Tearing down tenants dynamically is not supported
  ("Neither Marten nor Wolverine is able to dynamically tear down tenants yet").
- Disabled tenants are rejected with `UnknownTenantIdException` (conjoined section).
Safest approach for the project: store tenants in the platform master table via `UseMasterTableTenancy`, create
the tenant database and run migrations in a Worker provisioning flow, then register the tenant through the
tenant source; cover with an integration test that adds a tenant while the host runs. If the custom
`ITenantSource<string>` is needed, read the source in the JasperFx/wolverine repository first.

## Tenant id detection and propagation
- Tenant id is envelope metadata (`Envelope.TenantId`); cascaded messages keep it, local or remote.
- `bus.InvokeForTenantAsync("t", msg)`, `bus.PublishAsync(msg, new DeliveryOptions { TenantId = "t" })`,
  cascading `WithTenantId("one")`, `bus.TenantId = id`.
- Handler parameter `TenantId tenantId` (JasperFx.MultiTenancy; resolved by type), `tenantId.Value`.
- Wolverine.HTTP: `opts.TenantId.IsRequestHeaderValue("tenant")`, `IsClaimTypeNamed`, `IsQueryStringValue`,
  `IsRouteArgumentNamed`, `IsSubDomainName()`, `DefaultIs(...)`, `DetectWith<T>()` (`ITenantDetection.DetectTenant(HttpContext)`),
  `AssertExists()` (400 ProblemDetails), `[NotTenanted]`, `[MaybeTenanted]`. The page is for Wolverine.HTTP endpoints;
  for plain Minimal APIs resolve the tenant yourself and pass `DeliveryOptions.TenantId`/`InvokeForTenantAsync`.
- RabbitMQ per-tenant virtual hosts: `AddTenant("two", "vh2")`, `TenantIdBehavior` (`FallbackToDefault`,
  `IgnoreUnknownTenants`, `TenantIdRequired`), `GlobalSender()`, `GlobalListener()`.

## Conjoined tenancy (alternative, not the project choice)
`AddDbContextWithWolverineManagedConjoinedTenancy<T>` (6.21+), `ITenanted`, `CrossTenantWriteException`,
`PartitionPerTenant`, `IConjoinedTenantPartitions<T>`. Mentioned for completeness only.
