# Mapping: RabbitMQ concepts to the Wolverine skill

RabbitMQ is used only through Wolverine 6 (`WolverineFx.RabbitMQ`) from Api and Worker. This file says which
broker concept is configured by Wolverine. Do not duplicate Wolverine APIs here; the API names, examples and
verification marks live in `.tailor/skills/tech/wolverine/references/rabbitmq-transport.md` and
`.tailor/skills/tech/wolverine/SKILL.md`. Broker facts: other references in this skill (sources:
https://www.rabbitmq.com/docs and the Wolverine docs at https://wolverinefx.net/guide/messaging/transports/rabbitmq/).

| RabbitMQ concept | Who configures it | Where to read |
|---|---|---|
| Queue type (quorum vs classic) | Wolverine, per queue or globally for queues it declares. Wolverine docs say classic is the default, so set quorum explicitly | wolverine `rabbitmq-transport.md` "Connection and endpoints"; this skill `queues-and-dead-lettering.md` |
| Delivery limit (quorum) | Wolverine queue option; broker default 20 | same |
| Publisher confirms | Wolverine, off by default; enable it and confirm tracking so refused publishes surface (the outbox row must survive) | wolverine "Listener concurrency and prefetch"; this skill `reliability-and-clients.md` |
| Persistent messages | Wolverine publishing; durability of the application-level message comes from the durable outbox/inbox | wolverine `efcore-transactions-outbox.md` |
| Consumer acknowledgements | Wolverine listener mode (inline, buffered, durable inbox, native acks) decides when `basic.ack` happens | wolverine "Listener concurrency and prefetch" |
| Prefetch (QoS) | Wolverine `PreFetchCount` and parallelism settings | wolverine; sizing guidance in `reliability-and-clients.md` |
| Dead lettering | Wolverine adds `x-dead-letter-exchange` to queues it creates, plus its own dead-letter queue and database dead letters. The docs recommend policies over arguments, so decide who owns the DLX before provisioning | wolverine "Dead letters"; this skill `queues-and-dead-lettering.md` |
| Retries, circuit breaker | Wolverine error policies (application level), not broker features. Broker-level redelivery/delivery limit is a second safety net | wolverine "Retries and errors" |
| TTL | Not documented as a Wolverine-wide setting on the pages read; reply/system queues use a 30-minute TTL per Wolverine docs. Per-queue TTL via broker policy (`message-ttl`) is an option (UNVERIFIED how it interacts with Wolverine-declared queues) | `queues-and-dead-lettering.md` |
| Topology (exchanges, queues, bindings) | Wolverine auto-provisioning or externally owned resources | wolverine "Connection and endpoints" |
| Connection and channels | Wolverine uses the RabbitMQ .NET client; connection factory comes from the `UseRabbitMq` overloads or DI. Set a connection name via the factory if the API allows (UNVERIFIED) | wolverine; this skill `reliability-and-clients.md` |
| Users, vhosts, permissions | Broker side only. Wolverine does not create vhosts (docs). Permissions must allow whatever Wolverine provisions | this skill `operations.md` |
| Alarms, memory, disk, monitoring | Broker side only | this skill `operations.md` |
| Broker down at publish time | Wolverine durable outbox keeps messages; retry timing UNVERIFIED | wolverine "Broker down" |

## Project rules that follow

1. Pick one owner for topology: either Wolverine auto-provisions (broker user needs configure permission) or
   topology is defined by broker definitions and marked externally owned in Wolverine. Do not mix per queue.
2. Set quorum explicitly for every durable queue declared by Wolverine; do not rely on the classic default.
3. Keep Wolverine's retries finite and let broker `delivery-limit` plus a dead-letter route catch the rest.
4. Enable publisher confirmations in Wolverine, together with the durable outbox, before production.
5. Size `PreFetchCount` against the handler duration and the ack timeout (30 minutes default), within 100 to
   300 per consumer unless measurements say otherwise.
6. Alert on the dead-letter queues Wolverine creates (`wolverine-dead-letter-queue` by default per the Wolverine docs)
   with the Prometheus endpoint, in addition to Wolverine's own metrics (see
   `.tailor/skills/tech/wolverine/references/observability.md`).
