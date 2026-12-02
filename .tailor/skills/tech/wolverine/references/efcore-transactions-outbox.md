# EF Core transactions and outbox/inbox

Sources: https://wolverinefx.net/guide/durability/efcore.html ,
/guide/durability/efcore/transactional-middleware , /guide/durability/efcore/outbox-and-inbox ,
/guide/durability/efcore/operations , /guide/durability/efcore/migrations , /guide/durability/ ,
/guide/durability/postgresql , /guide/handlers/middleware , /guide/handlers/side-effects ,
/guide/handlers/persistence , /guide/http/validation , /guide/durability/idempotency

## Setup
```csharp
builder.UseWolverine(opts =>
{
    opts.PersistMessagesWithPostgresql(platformConnectionString);          // inbox/outbox storage
    opts.Services.AddDbContextWithWolverineIntegration<OrdersDbContext>(
        x => x.UseNpgsql(platformConnectionString));                       // maps envelope storage
    opts.UseEntityFrameworkCoreTransactions();                             // middleware, sagas, storage ops
    opts.Policies.AutoApplyTransactions();
    opts.Policies.UseDurableLocalQueues();
});
```
- Package `WolverineFx.EntityFrameworkCore`. Register the DbContext with `optionsLifetime: ServiceLifetime.Singleton`
  (docs: significant performance gain). Alternative to the integration helper: `modelBuilder.MapWolverineEnvelopeStorage()`.
- Tested providers: SQL Server and PostgreSQL. `PersistMessagesWithPostgresql(connectionString, "wolverine")`
  accepts a schema; overloads take `NpgsqlDataSource`.
- `AutoApplyTransactions()` applies the middleware to any handler depending on a `DbContext`. More than one
  DbContext type in a handler fails at startup; choose with `[Transactional(typeof(X))]`/`[Storage(typeof(X))]`;
  opt out with `[NonTransactional]`.
- Durable endpoints: `Policies.UseDurableOutboxOnAllSendingEndpoints()`, `Policies.UseDurableInboxOnAllListeners()`,
  per endpoint `UseDurableOutbox()`/`UseDurableInbox()`.
- Migrations: `UseEntityFrameworkCoreWolverineManagedMigrations()`, `UseResourceSetupOnStartup()`,
  `dotnet run -- resources setup`, `db-apply`, `db-patch`.

## Who owns SaveChanges
Wolverine, via the middleware (docs: "Wolverine calls `SaveChangesAsync()` for you" when returning storage
actions; a sample comment says the middleware's SaveChangesAsync postprocessor commits as one transaction).
- `Eager` (default): `DbContext.Database.BeginTransactionAsync()` before the handler. Per handler:
  `[Transactional(Mode = TransactionMiddlewareMode.Eager)]`; isolation `[Transactional(IsolationLevel = ...)]`
  or `UseEntityFrameworkCoreTransactions().WithIsolationLevel(...)` (Eager only).
- `Lightweight`: no explicit transaction; `SaveChangesAsync()` is the boundary; outbox rows go in the same call
  (since 6.41). "Cannot give you a rollback": a handler that calls SaveChanges itself and then throws has committed.
- Outside handlers: `IDbContextOutbox<T>` with `outbox.DbContext`, `PublishAsync`, `SaveChangesAndFlushMessagesAsync()`;
  with a plain `IDbContextOutbox` call `outbox.Enroll(dbContext)` first. `MultiFlushMode.OnlyOnce` is the default.
- Messages cascaded from a handler are written to the outbox in the transaction and sent after commit.

## Guaranteeing a failed Result<T> does NOT commit
**The docs do not mention `Result<T>` or any Result-aware rollback.** The pages read never state that a returned
failure value skips SaveChanges, and they say nothing about the ChangeTracker or about when the middleware
skips SaveChanges after an early return. Treat the following as the documented mechanisms, ordered by safety:

1. **Do not track changes until the outcome is known** (design rule, not a Wolverine feature). Run all checks
   first, and only then add/modify entities. A failure then leaves nothing for SaveChanges to write.
2. **Return `Storage.Nothing<T>()` / `IStorageAction<T>`** (documented: "persist nothing"; returning
   `IStorageAction<T>` applies the transactional middleware and Wolverine performs the write). The handler
   returns `IStorageAction<T>` for the success branch (`Storage.Insert(entity)`) and `Storage.Nothing<T>()` for the
   failure branch. Combine with an outgoing result type via a tuple. This only avoids Wolverine-issued writes;
   it does not untrack entities you already attached to the DbContext (UNVERIFIED whether the commit still occurs).
3. **Stop before the handler**: a `Before`/`Load`/`Validate` method returning `HandlerContinuation.Stop`
   (middleware page) means the handler body never runs. For HTTP/message handlers a `ProblemDetails` return from
   `Validate` stops handling unless it is `WolverineContinue.NoProblems` (validation page). Whether the
   transactional commit is skipped after Stop is not stated (UNVERIFIED), but no handler code ran so nothing
   was tracked by it.
4. **Throw an exception** from the handler in `Eager` mode: the explicit transaction was opened before the
   handler; the docs say `Lightweight` "cannot give you a rollback" and "If you want the undo, use `Eager`".
   Map the exception to your Result at the Api boundary.
5. **Explicit control** (not documented as a Wolverine API): `[NonTransactional]` on the handler and manage the
   DbContext yourself, or call `ChangeTracker.Clear()` (plain EF Core) before returning the failure. Both
   are outside what the Wolverine docs describe.

Recommendation: combine 1 and 3 (decide first, mutate last), force `Eager` mode, and add an integration
test asserting that a failing command leaves the row count unchanged and the outbox (`wolverine_outgoing_envelopes`)
empty. Raise the question upstream (JasperFx Discord/GitHub) if you need a guarantee for post-mutation failures.

## Outbox/inbox facts
- Outbox: stored in the application database, relayed after commit (no ghost messages). Inbox persists received
  messages until handled/expired/dead-lettered. Local queues go straight to the inbox.
- Tables mentioned: `wolverine_outgoing_envelopes`, `wolverine_dead_letters`, `wolverine_tenants`.
- Settings: `Durability.OutboxStaleTime`, `InboxStaleTime`, `MarkAsHandledBatchSize`,
  `MaximumBrokerRedeliveries`, `MaximumAckAttempts`, `KeepAfterMessageHandling` (default 5 min),
  `MessageDeduplicationMode`, `DeduplicationWindow`, `MessageIdentity.IdAndDestination`.
- `DurabilityMode` values are not described on the pages read; `opts.Durability.Mode = DurabilityMode.Solo`
  appears on the testing page.
- Idempotency: database per tenant forces the "compensated claim" path (idempotency page).

## Project note (aspiready)

This section records what the project verified; the sections above stay as derived from the official docs.

- **Decide first, mutate last is mandatory.** In the project's tests a handler that changed tracked entities
  and then returned a failure result still committed: the transactional middleware saves whatever the context
  tracks. A handler therefore reads and decides first and returns the failure before it adds, updates or
  removes anything; only the success path touches the context and returns outgoing messages.
- Proven with the real handlers (bootstrap, prepare installer invitation, accept installer invitation): a
  failure decided before any change writes 0 rows and 0 outgoing envelopes; a `Validate` that stops writes
  nothing; an exception rolls the whole transaction back; success writes the rows and exactly one envelope.
  FluentValidation stops a request before the handler runs.
- Every handler that can fail on business grounds gets an integration test asserting the row counts and the
  outgoing envelopes after the failure, next to the success test.
- Handler code is generated at startup (`TypeLoadMode.Dynamic`, `WolverineFx.RuntimeCompilation`, ADR 0023).
