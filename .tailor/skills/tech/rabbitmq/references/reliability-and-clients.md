# Confirms, acknowledgements, prefetch, connections

Sources: https://www.rabbitmq.com/docs/confirms , https://www.rabbitmq.com/docs/publishers ,
https://www.rabbitmq.com/docs/consumers , https://www.rabbitmq.com/docs/connections ,
https://www.rabbitmq.com/docs/production-checklist

## Consumer acknowledgements

- Automatic mode: delivered once sent; can lose messages. Manual mode waits for explicit ack. Docs call
  automatic mode unsafe except for consumers that process efficiently at a steady rate.
- Methods: `basic.ack`, `basic.nack` (multiple allowed, RabbitMQ extension), `basic.reject` (single).
- `multiple = true` acks all outstanding tags up to and including the tag, per channel.
- Delivery tags are per channel; acking on another channel raises "unknown delivery tag" and closes the channel.
- `requeue = true` requeues; `false` dead-letters or discards. A requeued message returns to its original
  position when possible. Transient faults across all consumers can cause endless redelivery: track redelivery
  counts or delay requeues.
- Channel/connection loss: unacked deliveries are requeued with `redelivered = true`. Consumers must be
  idempotent (docs do not state this directly for consumers; it follows from redelivery, inference).
- Acknowledgement timeout: default 30 minutes, `consumer_timeout` (ms) in `rabbitmq.conf`, per queue
  `consumer-timeout` policy / `x-consumer-timeout`. Since 4.3 only quorum queues enforce it. On timeout the
  deliveries are returned to the queue; AMQP 0-9-1 consumer is cancelled if the client supports consumer cancel
  notifications, otherwise the channel closes with `PRECONDITION_FAILED`.

## Prefetch (QoS)

- `basic.qos` prefetch count; `0` means unlimited. Docs: 100 to 300 usually good; higher has diminishing
  returns; `1` conservative but significantly reduces throughput, especially with high latency.
- Quorum queues cap prefetch at 2,000 (performs about the same as 300).
- Prefetch does not affect `basic.get`. Tune empirically.
- Sizing rule of thumb derived from the docs (inference): keep prefetch at least the number of messages the
  consumer processes in parallel, and low enough that unacked messages fit within the ack timeout.

## Publisher confirms

- Enable with `confirm.select`; transactional channels cannot enter confirm mode. Publishes are numbered from 1;
  broker replies `basic.ack` (with `multiple`) or `basic.nack`.
- Nack only on internal errors of the queue's Erlang process; ignore `requeue` there.
- Durable classic queue: persistent message confirmed after written to disk; quorum: after a quorum accepted it.
  Disk fsync batches every few hundred milliseconds, so confirm latency under load can be that high.
- Do not rely on confirm ordering.
- Strategies: streaming confirms (recommended), batch publish, publish-and-wait (anti-pattern).
- Unconfirmed messages after a failure: treat as undelivered after a period and republish only if safe
  (duplicates possible, so consumers need idempotency or deduplication).
- Persistent messages: `delivery_mode = 2` (1 is transient). Transient messages in durable queues are discarded
  on restart.
- Mandatory flag defaults to false; with true the broker returns unroutable messages and the publisher must
  handle returns. Alternate exchanges catch unroutable messages otherwise.
- Alarms: a memory or disk alarm blocks publishing connections; publishes may time out, so use confirms.

## Connections and channels

- Long-lived connections; close what is not needed. Monitor open count and open/close rates; steady growth
  signals a leak; rates consistently above 100/s warrant investigation.
- Separate connections for publishers and consumers (flow control hits publishing connections).
- Heartbeat timeouts below 5 s cause false positives. Automatic recovery: Java and .NET clients support it.
- Set `connection_name`. Channel limit per connection is negotiated and set by the server.
- Large connection counts: raise OS file handle limit, consider `collect_statistics_interval` 30-60 s.
- Writes already on the socket are not guaranteed delivered; recovery restores QoS, confirm mode, topology,
  bindings and consumers (client dependent).
