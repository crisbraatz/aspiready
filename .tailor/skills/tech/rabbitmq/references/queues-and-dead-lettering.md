# Queue types, delivery limit, dead lettering, TTL

Sources: https://www.rabbitmq.com/docs/quorum-queues , https://www.rabbitmq.com/docs/queues ,
https://www.rabbitmq.com/docs/dlx , https://www.rabbitmq.com/docs/ttl , https://www.rabbitmq.com/docs/upgrade

## Queue types (4.x)

| Type | Replication | Durability | Notes |
|---|---|---|---|
| Quorum | Raft replicated | Must be durable | Default choice for critical, long-lived queues |
| Classic | Not replicated in 4.x (classic mirroring removed) | Durable; transient non-exclusive deprecated | Exclusive queues must be classic |
| Stream | Replicated append-only log | Durable | Consumers track offsets; different feature set |

- Declare quorum with argument `x-queue-type = quorum`. Policies cannot set or change the type.
- Quorum initial group size: `x-quorum-initial-group-size`; default group size is 3, members on distinct nodes.
- Quorum queues do not support: non-durable queues, exclusive queues, server-named queues, global QoS.
- Use quorum for: orders/votes style data where loss matters, long-lived queues.
- Avoid quorum for: temporary/exclusive queues, high declare/delete churn, lowest latency, very long backlogs
  (5M+ messages), large fan-out (streams fit better).
- Transient non-exclusive classic queues: deprecated, cannot be declared by default since 4.3.0
  (`deprecated_features.permit.transient_nonexcl_queues = true` re-enables, slated for removal).

## Delivery limit and poison messages

- `delivery-limit` default 20 (since 4.0). Count is `x-delivery-count`; `x-acquired-count` tracks assignments.
- Since 4.3: `basic.nack` returns do not count toward the limit; `basic.reject` does. To rely on the limit to
  remove poison messages use `basic.reject` instead of nack-with-requeue.
- `-1` disables the limit (docs do not recommend).
- Exceeding the limit drops the message, or dead-letters it when a DLX is configured (reason `delivery_limit`).
- Docs recommend delayed retry (quorum queues, 4.3+, linear backoff) over relying on the limit.

## Dead lettering

- Reasons: `rejected` (nack/reject without requeue), `expired` (per-message TTL), `maxlen` (length limit),
  `delivery_limit`. Whole-queue expiry does not dead-letter.
- Policy keys: `dead-letter-exchange`, `dead-letter-routing-key`. Arguments `x-dead-letter-exchange`,
  `x-dead-letter-routing-key` win if both exist; docs strongly advise against hard-coding them.
- No routing key set: the message's original routing keys are used.
- Permissions: read on the source queue and write on the DLX, checked at queue declaration.
- Headers: `x-death` array (AMQP 0-9-1, most recent first; entries have queue, reason, count, time, exchange,
  routing keys), `x-opt-deaths` for AMQP 1.0, `x-first-death-queue|reason|exchange` fixed,
  `x-last-death-*` updated. `CC` removed on routing key change, `BCC` always removed.
- Classic queues dead-letter without confirms (messages can be lost if the target is down). Quorum queues
  support at-least-once dead lettering.
- `dead-letter-strategy` (quorum): `at-most-once` default; `at-least-once` requires `overflow=reject-publish`,
  a DLX and the `stream_queue` feature flag; `drop-head` overflow falls back to at-most-once; dead-lettered
  messages count toward queue limits and use more memory/CPU.
- Cycles: detected and dropped when no rejection occurred in the cycle.

Policy example (CLI, for operations; names from the docs, values are examples):

```text
rabbitmqctl set_policy -p aspiready dlx "^orders\." '{"dead-letter-exchange":"dlx"}' --apply-to queues
```

The `set_policy` command shape is UNVERIFIED on the pages read (policy keys are verified).

## TTL

- `message-ttl` policy / `x-message-ttl` argument (ms); per message `expiration` property (string). Lower wins.
  TTL 0 expires on arrival unless immediately deliverable.
- `expires` policy / `x-expires` argument (ms, positive): unused queue deletion; generally for transient classic
  queues; streams do not support it.
- Quorum queues dead-letter expired messages only when they reach the head of the queue.
- Messages with TTL use more metadata in quorum queues.

## Upgrade notes (4.x)

- 3.13.x, 4.0.x and 4.1.x must first upgrade to 4.2.x before 4.3.x/4.4.x. 3.13 with Khepri cannot upgrade to 4.x.
- Enable all stable feature flags before a rolling upgrade. Downgrades are unsupported.
- After upgrades run `rabbitmq-queues rebalance all` (multi-node).
