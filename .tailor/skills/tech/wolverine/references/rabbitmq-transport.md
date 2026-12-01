# RabbitMQ transport

Sources: https://wolverinefx.net/guide/messaging/transports/rabbitmq/ , /listening , /publishing ,
/deadletterqueues , /object-management , /performance , /multi-tenancy , and
https://wolverinefx.net/guide/messaging/listeners , /guide/handlers/error-handling , /guide/durability/

Package `WolverineFx.RabbitMQ` (docs spell it `WolverineFX.RabbitMQ`), uses the RabbitMQ .NET client.

## Connection and endpoints
```csharp
opts.UseRabbitMq(new Uri("amqp://localhost")).AutoProvision();
opts.UseRabbitMq(factory => { factory.UserName = "..."; factory.Password = "..."; });   // ConnectionFactory lambda
opts.ListenToRabbitQueue("orders", q => q.PurgeOnStartup = false);
opts.PublishAllMessages().ToRabbitQueue("outgoing").UseDurableOutbox();
opts.PublishMessage<OrderPlaced>().ToRabbitExchange("orders-x");   // PublishMessage<T> not shown on pages read: verify
```
- `AutoProvision()` creates missing exchanges/queues/bindings; `AddResourceSetupOnStartup()` does it at startup
  independent of AutoProvision; `AutoPurgeOnStartup()` (tests only).
- `DeclareQueue(name, q => ...)`, `DeclareExchange(...)`, `BindQueue()`, `BindExchange().ToQueue()`, `ExternallyOwned()`,
  `PrefixIdentifiers()`. Exchanges default to fanout.
- Queue type: classic by default; `QueueType.quorum` per queue or `UseQuorumQueues()`; `DeliveryLimit()`,
  `DeliveryLimitForDurableQuorumQueues()` (RabbitMQ 4.x defaults quorum delivery limit to 20).
- `UseRabbitMq()` with no arguments uses an `IConnectionFactory` from DI. `AddClusterNode` for clusters.
- "Durable queues": the pages read do not document an `IsDurable` flag. Durability of messages comes from
  the Wolverine durable inbox/outbox. Reply/system queues are durable with 30-minute TTL (UNVERIFIED for others).

## Listener concurrency and prefetch
- Default RabbitMQ listener mode: Inline, one message at a time per listener; `ListenerCount(n)` adds parallel
  channels/consumers; `ProcessInline()`.
- `BufferedInMemory(new BufferingLimits(1000, 500))` acks on receipt (crash can lose messages),
  `MaximumParallelMessages(n)`, `Sequential()`.
- `UseDurableInbox(...)` persists to message storage before ack (guaranteed delivery).
- `ProcessInParallelWithNativeAcks()` (6.30) holds the ack until the handler succeeds.
- `PreFetchCount(n)`: defaults `2 x MaximumParallelMessages` (buffered/durable), 100 inline. `PreFetchSize` was not found.
- `ConsumerDispatchConcurrency` (per endpoint or via `ConfigureChannelCreation`),
  `PartitionProcessingByGroupId(PartitionSlots.Five)` (fails at startup with `ProcessInline()`).
- `BufferingLimits.Maximum` default 1,000; exceeding it stops the listener.
- `opts.Policies.AllListeners(x => x.MaximumParallelMessages = 5)`.
- Publisher confirms off by default: `PublisherConfirmationsEnabled` and `PublisherConfirmationTrackingEnabled`
  (needed so refused publishes throw and the outbox row survives).

## Retries and errors
`opts.OnException<T>().RetryWithCooldown(...)`, `ScheduleRetry`, `MoveToErrorQueue`, `Discard`, `Requeue`;
listener `CircuitBreaker(cb => { cb.PauseTime = 1.Minutes(); cb.FailurePercentageThreshold = 10; ... })`
(`MinimumThreshold`, `TrackingPeriod`, `Include<T>()`, `Exclude<T>()`).

## Dead letters
- Default system queue `wolverine-dead-letter-queue`; `x-dead-letter-exchange` argument added to queues Wolverine creates.
- `CustomizeDeadLetterQueueing(new DeadLetterQueue("error-queue"))`, `ConfigureListeners(l => l.DeadLetterQueueing(...))`,
  per queue `.DeadLetterQueueing(new DeadLetterQueue("incoming-errors"))`,
  `DeadLetterQueueMode.InteropFriendly`, `EnableEnhancedDeadLettering()`, `DisableDeadLetterQueueing()`
  (then Wolverine's database dead letter storage, table `wolverine_dead_letters`),
  `EnableDeadLetterQueueRecovery()` (6.9, requires durable storage such as `PersistMessagesWithPostgresql`).

## Broker down
The pages read do not document retry/circuit-breaker behavior for an unreachable broker at startup or runtime
(UNVERIFIED). Documented: the .NET client fails over between `AddClusterNode` nodes; the durable outbox keeps
messages stored until sent, so publishing from handlers does not lose messages (with
`UseDurableOutboxOnAllSendingEndpoints()`); durable inbox + multi-tenant failure handling described in the
durability page. Add an integration test that stops the broker container and asserts outbox rows remain.

## Multi-tenancy
`AddTenant("two", "vh2")` / `AddTenant("four", uri)`; `TenantIdBehavior`; Wolverine does not create virtual hosts.
