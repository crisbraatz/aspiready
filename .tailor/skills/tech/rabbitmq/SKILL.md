---
name: rabbitmq
description: Use when designing, operating or reviewing RabbitMQ 4.4 for this project - quorum vs classic queues, publisher confirms, consumer acknowledgements, prefetch (QoS) sizing, dead lettering and delivery limits, TTL, connection and channel practices, users/vhosts/permissions, memory and disk alarms, the management plugin, the Prometheus endpoint, running the broker in Docker with a persistent volume and what happens on broker restart. RabbitMQ is used only through Wolverine (WolverineFx.RabbitMQ); read references/wolverine-mapping.md to know which concepts Wolverine configures. Facts come from rabbitmq.com/docs; unconfirmed items are marked UNVERIFIED.
---

# RabbitMQ 4.4 (4.4.2)

Official docs: https://www.rabbitmq.com/docs (version covered: 4.4.2; container `rabbitmq:4.4.2-management`). Depth lives in `references/`.

| Topic | Reference |
|---|---|
| Queue types, delivery limit, dead lettering, TTL | `references/queues-and-dead-lettering.md` |
| Publisher confirms, acks, prefetch, connections | `references/reliability-and-clients.md` |
| Production checklist, alarms, users, management, Prometheus, Docker, restart | `references/operations.md` |
| What Wolverine configures | `references/wolverine-mapping.md` |

## Project context

- The application never talks AMQP directly: Api and Worker use Wolverine (`WolverineFx.RabbitMQ`). Queue,
  exchange, prefetch, dead-letter and confirm settings are written through Wolverine (see
  `.tailor/skills/tech/wolverine`). This skill explains the broker side and the operations side.
- Single node on a VPS; locally the broker comes from Aspire. A single node tolerates no failure, so the
  safety net is durable storage, backups of the volume and the Wolverine durable outbox/inbox.

## Decisions (prescriptive)

1. Use **quorum queues** for every durable business queue. Docs: quorum queues are the default choice for
   durable, replicated queues, support confirms, acks, dead lettering, TTL and delivery limits.
2. Queue type is chosen at declaration with `x-queue-type = quorum`; a policy cannot set or change it. Changing
   the type later means a new queue and migration.
3. Classic queues in 4.x are not replicated. Use them only for high-churn, non-critical or exclusive queues.
   Non-durable non-exclusive classic queues cannot be declared by default since 4.3.
4. Publish **persistent** messages to durable queues, with **publisher confirms** on. A message not confirmed
   has no safety guarantee.
5. Consume with **manual acknowledgements**; ack only after the work is durably done. Make handlers
   idempotent: connection loss redelivers unacked messages with `redelivered = true`.
6. Set a **bounded prefetch**. Docs: 100 to 300 usually gives good throughput; quorum queues cap prefetch at
   2000 (about the same as 300); `1` is safest but slow. Tune by measurement.
7. Always configure **dead lettering** with a policy (not hard-coded arguments) and keep the quorum
   `delivery-limit` finite (default 20 since 4.0; `-1` disables it, not recommended).
8. One application user per application with minimal permissions on a dedicated vhost; delete `guest`.
9. Keep few, long-lived connections; separate connections for publishing and consuming.
10. Monitor with Prometheus (`rabbitmq_prometheus`, port 15692) and alert on alarms, queue depth, unacked
    messages and disk/memory headroom. The management UI is for inspection, not monitoring.

## Quorum queue essentials

- Raft-based; confirms are issued after a quorum replicated the message. On one node the group has one member:
  durable on disk but no failover (docs: three nodes are the practical minimum for fault tolerance;
  default group size is 3, UNVERIFIED how a single-node declare behaves in 4.4 beyond that the group is
  limited by available nodes).
- `delivery-limit` default 20; since 4.3 `basic.nack` returns do not count, `basic.reject` does. Exceeded:
  dropped or dead-lettered if a DLX exists.
- `dead-letter-strategy`: `at-most-once` (default) or `at-least-once`. At-least-once needs
  `overflow = reject-publish`, a configured DLX and the `stream_queue` feature flag; it costs memory and CPU.
- Memory: at least 32 bytes of in-memory index per message (about 1 MB per 30,000 messages). Shared WAL
  default limit 512 MiB: give the node at least 3x (start with 4x) the WAL limit in memory, and overprovision
  disk.
- Not supported: non-durable queues, exclusive queues, server-named queues, global QoS.
- Avoid for very long backlogs (5M+ messages), large fan-out or temporary queues.

## Acknowledgements and confirms

```text
basic.ack      message done, removed from the queue
basic.nack     negative ack; requeue=true returns it, false dead-letters or discards
basic.reject   single-delivery negative ack; counts toward the quorum delivery limit
confirm.select publisher confirms on a channel; broker answers basic.ack/basic.nack per publish
```

These are the broker-level meanings of what Wolverine applies for you (see `references/wolverine-mapping.md`).

- Delivery tags are per channel; ack on the channel that received the delivery or the channel is closed.
- Consumer acknowledgement timeout: default 30 minutes (`consumer_timeout` in `rabbitmq.conf`, ms; per
  queue `consumer-timeout` policy or `x-consumer-timeout`); since 4.3 applies only to quorum queues. On
  timeout the messages are requeued and the consumer is cancelled or the channel closed (AMQP 0-9-1).
  Long handlers must stay below it.
- Publisher confirm `basic.nack` is sent only on internal queue-process errors. Recommended strategy is
  streaming confirms (async); publish-and-wait per message is an anti-pattern for throughput.
- Mandatory flag (default false): unroutable messages are dropped unless an alternate exchange exists.
  Wolverine-declared topology normally avoids unroutable publishes; verify bindings after topology changes.

## Dead lettering and TTL

- Reasons: rejected/nacked without requeue, per-message TTL expiry, queue length limit, quorum delivery limit.
  A whole queue expiring does not dead-letter its messages.
- Prefer policy keys `dead-letter-exchange` / `dead-letter-routing-key`; arguments (`x-dead-letter-*`) win if
  both are set and require recreating the queue to change.
- Headers: `x-death` (most recent first), `x-first-death-*` fixed, `x-last-death-*` updated each time.
  Reasons: `rejected`, `expired`, `maxlen`, `delivery_limit`.
- Cycles are detected and dropped if no rejection happened in the cycle. For retry with delay prefer quorum
  queue delayed retry (4.3+) over DLX loops.
- TTL: `message-ttl` policy / `x-message-ttl` (ms); per message `expiration` string; lower wins. Quorum queues
  dead-letter expired messages only when they reach the queue head. `expires` / `x-expires` deletes unused
  queues, fits transient queues only.

## Connections and channels

- Long-lived connections, few of them; do not open one per message. Rates above 100 opens/s deserve review.
- Separate publisher and consumer connections so publisher flow control does not stall consumers.
- Heartbeat timeout below 5 seconds causes false disconnects; use automatic connection recovery (.NET client
  supports it); name connections (`connection_name`) so the management UI shows who owns them.
- Close unused channels; avoid `basic.get` polling.

## Operations quick list

- Memory: default `vm_memory_high_watermark.relative = 0.6`; recommended 0.4 to 0.7. In containers use
  `vm_memory_high_watermark.absolute` (cgroup limits may not be detected). The watermark does not cap usage.
- Disk: default `disk_free_limit` is 50 MB (development only). Set `disk_free_limit.absolute` to about the
  memory size (for example `4GB`).
- On either alarm, all publishing connections are blocked (consumers keep working). Alarms are cluster wide.
- File descriptors: at least 50K for the RabbitMQ user; production up to 500K is fine.
- Monitoring user: tag `monitoring`, permissions `^$ ^$ ^$`.
- Docker: image `rabbitmq:4-management` (community maintained); persistent data needs a volume
  (details UNVERIFIED in docs, see `references/operations.md`).
- Restart: durable queues recover; persistent messages in them survive; transient messages and transient
  queues do not. Unacked deliveries are requeued; clients must reconnect and redeclare topology.

## Pitfalls

- Declaring a queue again with different arguments (type, DLX, TTL, delivery limit) fails with
  `PRECONDITION_FAILED`: change via policy where allowed, otherwise delete and recreate deliberately
  (UNVERIFIED wording; behavior is the classic inequivalent-arg error).
- Hard-coding `x-dead-letter-exchange` on queues makes later changes require a redeploy and queue recreation.
- Treating the management UI as the monitoring system; it only keeps recent data and shares broker resources.
- Leaving `guest/guest` reachable (it is loopback-only by default; keep `loopback_users` default).
- Requeue loops on transient faults: use delayed retry, delivery limit and dead letters instead of endless
  `requeue = true`.

## Release notes (4.4.2)

- Minimum Erlang/OTP version is `27.0`.
- Fixes auto-delete exchange metadata recovery on virtual host boot, parallelized quorum queue leader health checks (reducing false positives under large quorum queue counts), CLI/replica handling for vhost + queue names over 255 bytes, and `definitions.skip_if_unchanged` failing properly instead of caching failed imports.

## References

- [RabbitMQ Documentation](https://www.rabbitmq.com/docs) — Version: RabbitMQ 4.4.2 — Verified: 2026-12-18
- [RabbitMQ Quorum Queues, Confirms, DLX & Production Checklist](https://www.rabbitmq.com/docs/quorum-queues) — Version: RabbitMQ 4.4.2 — Verified: 2026-12-18
- [rabbitmq/rabbitmq-server Releases (v4.4.2)](https://github.com/rabbitmq/rabbitmq-server/releases) — Version: 4.4.2 — Verified: 2026-12-18
