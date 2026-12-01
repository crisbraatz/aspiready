# Testing Wolverine apps

Sources: https://wolverinefx.net/guide/testing , /guide/durability/efcore.html ,
/guide/durability/efcore/migrations , /guide/http/integration-testing (listed, not read)

## Tracked sessions
```csharp
ITrackedSession session = await host.InvokeMessageAndWaitAsync(new CreateOrder(customerId, 10m));
session = await host.SendMessageAndWaitAsync(message);
session = await host.TrackActivity()
    .Timeout(1.Minutes())
    .InvokeMessageAndWaitAsync(message);          // or ExecuteAndWaitAsync(...)
```
- Default timeout 5 s; `Timeout(...)`, `IncludeExternalTransports()` (use carefully), `AlsoTrack(otherHost)`,
  `WaitForMessageToBeReceivedAt<T>(host)`, `WaitForExecutionOf<T>(count)`, `DoNotAssertOnExceptionsDetected()`,
  `IgnoreMessageType<T>()`, `IgnoreEnvelopes(e => ...)`, `WithCorrelationId`.
- Results: `session.Sent.SingleMessage<T>()`, `Executed`, `Scheduled`, `AllRecordsInOrder()`, `AllExceptions()`,
  `AssertNoExceptionsWereThrown()`, `PlayScheduledMessagesAsync(timeout)`.
- Exceptions in a tracked message raise `AggregateException` from the session.
- `PublishMessageAndWaitAsync` was not found on the page (UNVERIFIED).
- `ITrackedSession` interface name is an assumption from the return value; the page uses `var session`.

## Disabling external transports
`services.DisableAllExternalWolverineTransports()` in `ConfigureServices` (also with
`AlbaHost.For<Program>(...)`), or `opts.StubAllExternalTransports()`. `services.RunWolverineInSoloMode()` /
`opts.Durability.Mode = DurabilityMode.Solo` speeds up cold starts. With Testcontainers RabbitMQ, keep the transport
and use `IncludeExternalTransports()` only for tests that need the broker.

## Isolation
- `host.ResetResourceState()` resets all stateful resources (efcore overview page: "a broader hammer");
  `host.ResetAllDataAsync<T>()` resets one DbContext's data and reruns `IInitialData<TContext>` seeders.
- `ClearAllWolverineStorageAsync()` rebuilds envelope storage and empties queue transport tables.
- The testing page does not discuss Respawn. Suggested (not from docs): Respawn the application tables between
  tests, ignore Wolverine tables (`wolverine_*` schema) or let `ClearAllWolverineStorageAsync()` clear them, and
  respawn each tenant database in a loop. Do not run both resetters concurrently.

## Stubs and unit helpers
`StubWolverineMessageHandling<TMessage, TResponse>(...)`, `WolverineStubs(...)`, `ClearAllWolverineStubs()`,
`ShouldHaveMessageOfType<T>()`, `TestMessageContext` (spy for `IMessageContext`). Handlers written as pure
static functions are unit-tested by calling them directly.

## xUnit v3 + Testcontainers pattern
Share one PostgreSQL and one RabbitMQ container per collection fixture, build the host once, run
`InvokeMessageAndWaitAsync`, assert on database state, reset in `IAsyncLifetime`. Mark tests that need real
brokers separately. Assert the failed-Result case leaves no rows and no outbox rows.
