# 2. Orchestrate with the Aspire 17 AppHost and keep host defaults in Core

Status: Accepted · 2026-12-01

## Context
The system has many resources (Api, Worker, PostgreSQL, RabbitMQ, Valkey, RustFS, Mailpit, Caddy, Angular
dev server, dashboard). Developers need one command to run them all, and delivery needs a Compose file that
matches the local topology. Aspire usually adds a `ServiceDefaults` project shared by the services.

## Decision
Use the Aspire 17 AppHost (`Aspiready.AppHost`, project-based) to compose every resource locally and to
generate the Docker Compose file for delivery (`aspire publish`). There is no `ServiceDefaults` project:
OpenTelemetry, health check registration, service discovery and HTTP resilience live in
`Aspiready.Core/Infrastructure` as `IHostApplicationBuilder` extensions shared by Api and Worker. HTTP health
endpoint mapping stays in Api, which owns HTTP; the Worker exposes health through local Generic Host state
and command probes.

## Alternatives
- A separate `ServiceDefaults` project: rejected to keep the number of projects small and the defaults next
  to the rest of the infrastructure code.
- Hand-written Docker Compose for local development: rejected because it would diverge from delivery.

## Consequences
- One `aspire run` starts the full stack; the published Compose file stays aligned with it.
- Core references the hosting, resilience and OpenTelemetry packages directly.
