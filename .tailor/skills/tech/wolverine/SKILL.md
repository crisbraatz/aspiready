---
name: wolverine
description: Use when writing or reviewing Wolverine 7 (JasperFx, NuGet WolverineFx 7.2.0) code on .NET 10 - message handlers and IMessageBus.InvokeAsync from Minimal APIs, cascading messages and middleware, TimeProvider integration, strict ServiceLocationPolicy, 1:1 handler chains, EF Core transactional middleware (OnCommitFailed, read-only skipping) with PostgreSQL durable inbox/outbox, database-per-tenant multi-tenancy, RabbitMQ transport, FluentValidation middleware, OpenTelemetry, and testing with tracked sessions, Testcontainers and Respawn. Every API name comes from the official docs at wolverinefx.net and JasperFx/wolverine releases; items the docs do not state are marked UNVERIFIED.
---

# Wolverine 7 (7.2.0)

Wolverine is a message bus and mediator with convention-based handlers, a transactional inbox/outbox and
broker transports. Official docs: https://wolverinefx.net/guide/. Depth lives in `references/`; read the
file for the topic you touch.

| Topic | Reference |
|---|---|
| Handlers, InvokeAsync, cascading, middleware, return values | `references/handlers-and-invocation.md` |
| EF Core transactions, outbox/inbox, failed Result must not commit | `references/efcore-transactions-outbox.md` |
| Database per tenant, runtime tenants | `references/multi-tenancy-database-per-tenant.md` |
| RabbitMQ | `references/rabbitmq-transport.md` |
| FluentValidation | `references/fluentvalidation.md` |
| Testing | `references/testing.md` |
| Observability | `references/observability.md` |

## Project shape

- Api (Minimal APIs) calls Core only through `IMessageBus.InvokeAsync` / `InvokeAsync<T>`.
- Core owns handlers, validators and persistence under `Features/<area>/<capability>/<operation>`.
- Worker runs async execution (listeners) and bootstrap/migrations.
- Platform PostgreSQL database holds Wolverine message storage; one PostgreSQL database per organization
  (tenant). RabbitMQ is the broker. Tests use xUnit v3, Testcontainers and Respawn.

## Handlers

- Type name ends with `Handler` or `Consumer`; method is `Handle`/`HandleAsync` (or `Consume`/`ConsumeAsync`).
  The first parameter is the message; other parameters are injected (services, `Envelope`,
  `CancellationToken`, `IMessageBus`, `TenantId`, `DateTimeOffset now`).
- Prefer `static` handlers and a message/response record pair per operation.
- Return values drive behavior: a returned message is cascaded (published), tuples handle each item,
  `OutgoingMessages` collects several, `IStorageAction<T>` persists, `ISideEffect` runs inline.

```csharp
namespace Core.Features.Orders.Create.CreateOrder;

public sealed record CreateOrder(Guid CustomerId, decimal Total);

public sealed record OrderCreated(Guid OrderId);

public static class CreateOrderHandler
{
    public static OrderCreated Handle(
        CreateOrder command,
        OrdersDbContext db)
    {
        Order order = new(command.CustomerId, command.Total);
        db.Orders.Add(order);

        // Wolverine's transactional middleware calls SaveChangesAsync and flushes the outbox.
        return new OrderCreated(order.Id);
    }
}
```

With `InvokeAsync<OrderCreated>` the returned value is the response; since Wolverine 3.0 it is NOT also
cascaded as a message unless `[AlwaysPublishResponse]` is used. To cascade, return a tuple such as
`(OrderCreated, OrderPlaced)` (tuple + `InvokeAsync<T>` response selection is UNVERIFIED in the docs read).

## Calling from the Api

```csharp
app.MapPost("/orders", async (CreateOrder command, IMessageBus bus, CancellationToken ct) =>
{
    OrderCreated created = await bus.InvokeAsync<OrderCreated>(command, ct);
    return Results.Created($"/orders/{created.OrderId}", created);
});
```

`InvokeAsync` runs local handlers inline on the calling thread, applies retry rules for transient errors and
rethrows handler exceptions to the caller. Remote invocation waits for an ack (5 s default timeout).
Use `SendAsync` (throws without a subscriber), `PublishAsync` (no subscriber is fine) and `ScheduleAsync`
for asynchronous work. For a specific tenant: `bus.InvokeForTenantAsync("tenant1", message)` or
`new DeliveryOptions { TenantId = "tenant1" }`.

## Transactions and outbox (EF Core + PostgreSQL)

- Package `WolverineFx.EntityFrameworkCore` plus `WolverineFx.Postgresql`.
- `opts.PersistMessagesWithPostgresql(connectionString)`, `opts.UseEntityFrameworkCoreTransactions()`,
  `opts.Policies.AutoApplyTransactions()`, `opts.Policies.UseDurableLocalQueues()`,
  `UseDurableOutboxOnAllSendingEndpoints()`, `UseDurableInboxOnAllListeners()`.
- Register contexts with `AddDbContextWithWolverineIntegration<T>()` (adds envelope mapping).
- Default mode is `Eager` (explicit `BeginTransactionAsync` before the handler). `Lightweight` relies only on
  `SaveChangesAsync`. Do not call `SaveChangesAsync` yourself in handlers: Wolverine owns it.
- A failed domain `Result<T>` must not commit: do the validation BEFORE mutating tracked entities, or return
  `Storage.Nothing<T>()`, or stop in a `Before`/`Validate` method with `HandlerContinuation.Stop`. The docs
  do not describe a Result-aware rollback; see `references/efcore-transactions-outbox.md`.

## Multi-tenancy

- Tenant id is envelope metadata; cascaded messages inherit it; inject `TenantId` (JasperFx.MultiTenancy).
- Database per tenant with EF Core: `AddDbContextWithWolverineManagedMultiTenancy<T>(...)` plus tenants from
  `RegisterStaticTenants(...)` (static) or `UseMasterTableTenancy(...)` (table `wolverine_tenants`).
- Each tenant database gets its own inbox/outbox and durability agent.
- ASP.NET Core detection: `opts.TenantId.IsClaimTypeNamed("tenant")`, `IsRequestHeaderValue`, etc. inside
  `MapWolverineEndpoints`; only needed for Wolverine.HTTP endpoints, not for Minimal APIs calling the bus
  (set `DeliveryOptions.TenantId` / use `InvokeForTenantAsync` yourself).
- Runtime-added tenant databases: see `references/multi-tenancy-database-per-tenant.md` (documented only
  partly; follow the explicit UNVERIFIED notes).

## RabbitMQ

```csharp
opts.UseRabbitMq(new Uri(rabbitConnectionString)).AutoProvision();
opts.ListenToRabbitQueue("orders")
    .UseDurableInbox()
    .ListenerCount(2)
    .PreFetchCount(100);
opts.PublishMessage<OrderPlaced>().ToRabbitQueue("orders").UseDurableOutbox();
```

Package `WolverineFx.RabbitMQ`. Listener modes: inline (default), `BufferedInMemory()`, `UseDurableInbox()`.
Publisher confirms are off by default. See `references/rabbitmq-transport.md`.
Note `PublishMessage<T>()` was not shown on the publishing page that was read; the verified form is
`PublishAllMessages().ToRabbitQueue(...)`. Check before use (UNVERIFIED for `PublishMessage<T>`).

## Validation

Package `WolverineFx.FluentValidation`; `opts.UseFluentValidation()` discovers `IValidator<T>`. A failure
throws `FluentValidation.ValidationException` before the handler runs (and the policy discards the message
for async messages). Map the exception to a result/ProblemDetails in the Api (exception handler), or write an
`IFailureAction<T>`. For HTTP endpoints, `WolverineFx.Http.FluentValidation` +
`UseFluentValidationProblemDetailMiddleware()` returns ProblemDetails 400.

## Error handling

`opts.OnException<T>().RetryWithCooldown(50.Milliseconds(), 100.Milliseconds())`, `.ScheduleRetry(...)`,
`.MoveToErrorQueue()`, `.Discard()`, `.Requeue()`; circuit breaker on listeners with `.CircuitBreaker(...)`.
`opts.PublishFaultEvents()` publishes `Fault<T>`. Dead-letter rows live in `wolverine_dead_letters`.

## Testing

- `await host.InvokeMessageAndWaitAsync(message)` / `SendMessageAndWaitAsync` / `TrackActivity()...`.
- `services.DisableAllExternalWolverineTransports()` for tests without a broker (or use a Testcontainers
  RabbitMQ and `IncludeExternalTransports()`).
- Isolation: `host.ResetResourceState()` or `ClearAllWolverineStorageAsync()`, plus Respawn for application
  tables. See `references/testing.md`.

## Observability

`AddSource("Wolverine")` for traces, `AddMeter("Wolverine*")` for metrics; `Envelope.TenantId` is carried and
`tenant.id` is a metrics tag. See `references/observability.md`.

## Wolverine 7.x changes (7.0–7.2.0)

- **Target frameworks & defaults**: drops `.NET 8.0` (targets `net10.0` / `net11.0`); ~30 previously opt-in behaviors are enabled by default (`.RestoreV6Defaults()` exists only as a temporary migration escape hatch). `Newtonsoft.Json` integration moved to standalone `WolverineFx.Newtonsoft`.
- **`TimeProvider` integration**: Wolverine registers `TimeProvider.System` via `TryAddSingleton`; a custom/test registration (such as `FakeTimeProvider`) overrides it across internal timing, scheduling, saga timeouts, and tracked sessions (`PlayScheduledMessagesAsync(advanceBy:)`).
- **Strict `ServiceLocationPolicy`**: defaults to `NotAllowed` (was `AllowedButWarn`), throwing `InvalidServiceLocationException` at startup if code generation falls back to runtime service location.
- **1:1 handler chains**: message types with multiple handlers now map each handler type to its own separate queue rather than a legacy shared queue.
- **EF Core & PostgreSQL (7.1–7.2)**:
  - `OnCommitFailed` handler/middleware/endpoint convention triggers when a transactional commit loses an optimistic concurrency race; `ConcurrencyException` maps to HTTP 409 Conflict by default on Wolverine HTTP endpoints.
  - `AutoApplyTransactions()` automatically skips database transactions and outbox flushing on read-only HTTP endpoints.
  - Mixing multiple persistence providers in one handler without explicit `[Transactional(typeof(X))]` or `[NonTransactional]` fails early at code-generation time.
  - Base saga types add `LastModified` and `CompletedAt` columns (mapped in EF Core) and support parent/child sagas (`StartChild<TChild>`, `HasRunningChildren()`).

## Rules of thumb

- One handler per message; the Api never touches the DbContext.
- No `SaveChangesAsync` in handlers; no `var`; braces always; file-scoped namespaces.
- Keep Wolverine-managed schema creation in the Worker (bootstrap), not the Api.
- Do not invent options: when a doc page is silent, say so in an ADR and test the behavior.

## References

- [Wolverine Documentation — Guide](https://wolverinefx.net/guide/) — Version: Wolverine 7.2.0 — Verified: 2026-12-18
- [Wolverine Documentation — Handlers, Persistence & Multi-tenancy](https://wolverinefx.net/guide/durability/efcore.html) — Version: Wolverine 7.2.0 — Verified: 2026-12-18
- [Wolverine Documentation — RabbitMQ Transport](https://wolverinefx.net/guide/messaging/transports/rabbitmq/) — Version: Wolverine 7.2.0 — Verified: 2026-12-18
- [Wolverine Documentation — Testing & Tracked Sessions](https://wolverinefx.net/guide/testing) — Version: Wolverine 7.2.0 — Verified: 2026-12-18
- [JasperFx / Wolverine GitHub Releases (7.0–7.2)](https://github.com/JasperFx/wolverine/releases) — Version: Wolverine 7.2.0 — Verified: 2026-12-18
