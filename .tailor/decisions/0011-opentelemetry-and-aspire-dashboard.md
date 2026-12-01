# 11. Use OpenTelemetry with the Aspire Dashboard

Status: Accepted · 2026-12-01

## Context
Operators need traces, metrics and logs that follow a request through Api, persistence, outbox, RabbitMQ and
Worker.

## Decision
OpenTelemetry 1.21.0 (traces, metrics, structured logs correlated with trace and span, with organization
and trace context propagated across components), configured in Core host defaults. The Aspire Dashboard
(`mcr.microsoft.com/aspire/dashboard:17.0.0`) runs in every environment: from the AppHost locally, and as a
container behind Caddy in staging and production with browser-token authentication and an OTLP API key. Its
storage is in memory only, which is documented. The OTLP endpoint is configurable per environment. Database
tracing uses `Npgsql.OpenTelemetry`.

## Alternatives
- Adding a Grafana LGTM stack: rejected as too heavy for a single VPS.

## Consequences
- Telemetry is lost when the dashboard restarts; adopters can point OTLP elsewhere.
- The EF Core instrumentation is prerelease and is not used.
