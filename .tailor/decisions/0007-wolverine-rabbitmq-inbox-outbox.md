# 7. Use Wolverine with RabbitMQ and per-database inbox and outbox

Status: Accepted · 2026-12-01

## Context
Operations must be reliable across the database and the broker (e-mail, background work), and handlers
should be easy to test.

## Decision
WolverineFx 6.66.1 (with `.EntityFrameworkCore`, `.Postgresql` message storage, `.RabbitMQ` and
`.FluentValidation`) and RabbitMQ 4.4.1 (image `rabbitmq:4.4.1-management`). Each database has its own inbox
and outbox. Quorum queues are set explicitly. Api and Worker both use it; e-mail is sent only by the Worker
through the outbox with durable retry.

## Alternatives
- Wolverine with only its PostgreSQL transport (no broker): fewer containers, rejected in favor of a
  conventional broker.
- Other messaging libraries: rejected for the lack of an integrated transactional outbox.

## Consequences
- One more stateful service to operate and back up.
- Dynamic discovery of tenant databases by Wolverine is undocumented and needs a spike, with a custom
  tenant source as fallback.
