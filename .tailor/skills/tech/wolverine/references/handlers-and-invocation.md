# Handlers and invocation

Sources: https://wolverinefx.net/guide/handlers/ , /guide/handlers/return-values , /guide/handlers/cascading ,
/guide/handlers/middleware , /guide/handlers/side-effects , /guide/handlers/persistence ,
/guide/handlers/error-handling , /guide/messaging/message-bus

## Conventions
- Handler type name suffixed `Handler` or `Consumer`; method `Handle`/`Consume` (`HandleAsync`/`ConsumeAsync`
  also appear in samples). First argument is the message.
- Static handlers are a small performance gain; instance handlers are scoped to one message.
- Method injection: IoC services, `Envelope`, `DateTime now`/`DateTimeOffset now`, `CancellationToken`,
  `IMessageContext`/`IMessageBus`, `TenantId` (JasperFx.MultiTenancy).
- Discovery rules page: /guide/handlers/discovery (not read in depth).

## IMessageBus
```csharp
await bus.InvokeAsync(new DebitAccount(1111, 100));
AccountStatus status = await bus.InvokeAsync<AccountStatus>(new DebitAccount(1111, 250));
await bus.SendAsync(message);      // throws if no subscriber
await bus.PublishAsync(message);   // ok without subscribers
await bus.ScheduleAsync(message, DateTimeOffset.UtcNow.AddDays(1));
await bus.InvokeAsync<Results>(new Numbers(5, 6), new DeliveryOptions { TenantId = "north.america" });
await bus.InvokeForTenantAsync("tenant1", new CreateTodo("x"));
```
- `InvokeAsync`: local handlers run inline on the caller, retry rules apply to transient errors; remote
  invocation waits for ack, 5 s default timeout.
- `InvokeAsync<T>`: returns the handler's declared response; since 3.0 not cascaded unless published
  explicitly or `[AlwaysPublishResponse]`.
- `DeliveryOptions`: headers (`WithHeader`), expiration, scheduling, `TenantId`, `SagaId`, `RequireResponse<T>()`.
- Exceptions thrown by the handler surface to the `InvokeAsync` caller: UNVERIFIED on the page read; the
  testing page states tracked sessions throw `AggregateException`.

## Return values (return-values page)
`void`, `Task`, `ValueTask`, `IEnumerable<object>`, `IAsyncEnumerable<object>`, `ISideEffect`,
`OutgoingMessages`, `Saga` subclasses, any other type = cascaded message. A tuple handles each item as its
own return value. `null` is ignored.

## Cascading (cascading page)
Cascaded messages are equivalent to `PublishAsync`, sent only after the original message succeeds.
`OutgoingMessages` supports `RespondToSender()`, `Delay(message, time)`, `Schedule(message, dateTimeOffset)`.
`Respond.ToSender(msg)`, `msg.DelayedFor(10.Minutes())`, `msg.ScheduledAt(dto)`, `ToEndpoint("name")`,
`ToDestination(uri)`, `WithDeliveryOptions(...)`, `WithTenantId("one")`.

## Middleware (middleware page)
Method names, case sensitive: Before/BeforeAsync/Load/LoadAsync/Validate/ValidateAsync (before),
After/AfterAsync/PostProcess/PostProcessAsync, AfterCommit/AfterCommitAsync, Finally/FinallyAsync.
A Before-type method may return `HandlerContinuation.Stop` (alone or inside a tuple) so the handler does not run:
```csharp
public static (HandlerContinuation, Account?, OutgoingMessages) Load(...)
```
`After` runs before the transaction commits; `AfterCommit` (or `[WolverineAfterCommit]`) after a durable write,
and does not run if the commit throws. Apply with `opts.Policies.ForMessagesOfType<T>().AddMiddleware(typeof(X))`,
`opts.Policies.AddMiddleware<X>(chain => ...)`, `[Middleware(typeof(X))]`, or an `IHandlerPolicy`.
Returning `OutgoingMessages` from middleware does not work for HTTP endpoints. Not documented on that page:
`[WolverineBefore]`, returning `IResult` from middleware.

## Side effects and storage
`ISideEffect` (method `Execute`/`ExecuteAsync`) runs inline within the same logical transaction. Do not declare
`ISideEffect` as the return type; return the concrete type. `IStorageAction<T>` via `Storage.Insert/Update/Store/
Delete/Nothing<T>()`; `UnitOfWork<T>`. `[Entity]` loads an entity by `id`/`<Type>Id`; missing = log and stop
(handlers) or 404 (HTTP); `OnMissing` options `Simple404`, `ProblemDetailsWith400`, `ProblemDetailsWith404`,
`EmptyContentWith204`, `ThrowException`.

## Error handling
`opts.OnException<T>()` (global via `opts.Policies.OnException<T>()`), `RetryTimes(n)`,
`RetryWithCooldown(...)`, `ScheduleRetry(...)`, `Requeue()`, `Discard()`, `MoveToErrorQueue()`,
`Requeue().AndPauseProcessing(...)`; per-handler static `Configure(HandlerChain chain)`; jitter
`WithFullJitter()`; `opts.PublishFaultEvents()`. `RetryOnce` was not found on the page (UNVERIFIED).
