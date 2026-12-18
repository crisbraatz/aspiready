# Observability and health checks

Aspiready wires OpenTelemetry `1.22.0` traces, metrics, and structured logs into both `Aspiready.Api` and `Aspiready.Worker` through shared host defaults, paired with the Aspire Dashboard locally and in Docker Compose (ADR 0011).

## OpenTelemetry instrumentation

Both hosts call `HostDefaultsExtensions.AddHostDefaults()`, which configures `OpenTelemetryHostingExtensions.AddOpenTelemetryDefaults()`:

- **Logs**: `builder.Logging.AddOpenTelemetry` with `IncludeFormattedMessage = true` and `IncludeScopes = true`, correlating structured logs from API endpoints and Wolverine worker handlers with trace and span IDs.
- **Resource**: Tags telemetry with `service.name` (`ApplicationName`) and `deployment.environment.name` (`EnvironmentName`).
- **Shared metrics and traces**: `AddHttpClientInstrumentation()` (metrics + traces, rewriting `url.full` to origin only via `GetLeftPart(UriPartial.Authority)` so storage object paths never leak into spans), `AddRuntimeInstrumentation()` (metrics), and `AddNpgsql()` (`Npgsql.OpenTelemetry` `10.0.4`, registered in `PersistenceHostingExtensions.AddPlatformPersistence` for both API and Worker, tracing platform, organization, and Wolverine PostgreSQL outbox/inbox queries).
- **API-only instrumentation** (`TelemetryExtensions.AddApiTelemetry`): adds `AddAspNetCoreInstrumentation()` for metrics and traces, filtering out `/health*` requests and clearing `url.query` from HTTP spans so query parameters are never recorded.
- **OTLP export**: `.UseOtlpExporter()` (`OpenTelemetry.Exporter.OpenTelemetryProtocol` `1.22.0`) activates whenever `OTEL_EXPORTER_OTLP_ENDPOINT` is configured. EF Core prerelease instrumentation is intentionally omitted (ADR 0011).

## Aspire Dashboard (local and Compose)

- **Local development**: `Aspiready.AppHost` runs the Aspire Dashboard on `https://localhost:17025` (OTLP on `https://localhost:21083`), proxied by Caddy at `https://dashboard.localhost`. The one-click login token URL is printed by `aspire run`.
- **Docker Compose deployments**: `aspire publish` includes `compose-dashboard` (`mcr.microsoft.com/aspire/dashboard:17.0.1`) with forwarded headers enabled and no published host ports.
  - Caddy serves it at `https://<DASHBOARD_ADDRESS>` with automatic Let's Encrypt TLS.
  - Browser access uses `Dashboard__Frontend__AuthMode=BrowserToken` (`DASHBOARD_BROWSER_TOKEN`).
  - OTLP ingestion uses `Dashboard__Otlp__AuthMode=ApiKey` (`DASHBOARD_OTLP_API_KEY`), sent by API and Worker via `OTEL_EXPORTER_OTLP_HEADERS=x-otlp-api-key=<DASHBOARD_OTLP_API_KEY>`.
  - Dashboard storage is in-memory only and resets on container restart; point `OTEL_EXPORTER_OTLP_ENDPOINT` to an external collector if you need long-term retention.

## API HTTP health checks

`HealthEndpoints.MapHealthEndpoints()` maps two `.ShortCircuit()` endpoints excluded from general rate limits and ASP.NET Core traces:

- **`GET /health/live`**: Runs only checks tagged `"live"` (`"self"`, always `Healthy`), confirming the process is responsive.
- **`GET /health/ready`**: Runs all registered checks (also configured as the AppHost HTTP health check):
  - `"self"` (`live`): always `Healthy`.
  - `"postgres"` (`ready`, `PostgresReadinessCheck`): runs `SELECT 1` on the platform `NpgsqlDataSource`; returns **`Unhealthy`** (`503`) on `NpgsqlException`.
  - `"rabbitmq"` (`ready`, `RabbitMqReadinessCheck`): checks Wolverine's RabbitMQ transport health; returns **`Unhealthy`** (`503`) on failure.
  - `"storage"` (`ready`, `StorageReadinessCheck`): checks RustFS bucket reachability with a 2-second timeout; returns **`Degraded`** (`200`) on failure so the app keeps serving with initials placeholders.
  - `"valkey"` (`ready`, `ValkeyReadinessCheck`, API only): pings Valkey with a 2-second timeout; returns **`Degraded`** (`200`) on failure while general rate limits fall back to local memory.

## Worker file health probe

`Aspiready.Worker` exposes no HTTP port and runs on the chiseled runtime image (`mcr.microsoft.com/dotnet/runtime:10.0.16-noble-chiseled-extra`, without `curl` or a shell), so health is checked through a local status file:

- `FileHealthHostingExtensions.AddFileHealthCheckPublisher()` registers `FileHealthCheckPublisher`, which periodically evaluates the worker's checks (`self`, `postgres`, `rabbitmq`, `storage`) every `HealthProbe:PublishPeriod` (default `15s`) and atomically writes `{"status","timestampUtc"}` (`FileHealthStatus`) via temp-file rename to `HealthProbe:StatusFilePath` (default `<temp>/aspiready-health.json`).
- Invoking the worker binary with the `health` argument (`Aspiready.Worker health`) skips host startup, calls `FileHealthProbe.IsHealthyAsync`, and exits `0` when the file exists, parses cleanly, has status `"Healthy"` or `"Degraded"`, and is no older than `HealthProbe:MaxAge` (default `60s`), or `1` otherwise.
- Published Compose configures the worker's Docker `HEALTHCHECK` as `["CMD", "/app/Aspiready.Worker", "health"]` (`interval: 30s`, `timeout: 10s`, `retries: 3`, `start_period: 30s`).

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Core/Infrastructure/Hosting/HostDefaultsExtensions.cs` | Composes OpenTelemetry, health checks, and HTTP client defaults |
| `src/Aspiready.Core/Infrastructure/Hosting/OpenTelemetryHostingExtensions.cs` | Shared OTel logs, metrics, traces, `url.full` sanitization, OTLP export |
| `src/Aspiready.Core/Infrastructure/Persistence/PersistenceHostingExtensions.cs` | Registers `Npgsql.OpenTelemetry` tracing |
| `src/Aspiready.Api/Infrastructure/TelemetryExtensions.cs` | API ASP.NET Core instrumentation, `/health` filter, `url.query` scrubbing |
| `src/Aspiready.Api/Infrastructure/HealthEndpoints.cs` | Maps `/health/live` and `/health/ready` with `.ShortCircuit()` |
| `src/Aspiready.Core/Infrastructure/Health/PostgresReadinessCheck.cs` | PostgreSQL `SELECT 1` readiness check |
| `src/Aspiready.Core/Infrastructure/Health/RabbitMqReadinessCheck.cs` | Wolverine RabbitMQ transport readiness check |
| `src/Aspiready.Core/Infrastructure/Storage/StorageReadinessCheck.cs` | RustFS reachability check (`Degraded` on outage) |
| `src/Aspiready.Api/Infrastructure/ValkeyReadinessCheck.cs` | Valkey ping check (`Degraded` on outage) |
| `src/Aspiready.Core/Infrastructure/Health/FileHealthCheckPublisher.cs` | Atomic JSON status file writer for the Worker |
| `src/Aspiready.Core/Infrastructure/Health/FileHealthProbe.cs` | Freshness and status evaluator for `Aspiready.Worker health` |
| `src/Aspiready.Worker/Program.cs` | `health` CLI entry point and file health publisher registration |
| `src/Aspiready.AppHost/Program.cs` | Compose Dashboard (`17.0.1`), OTLP API key, and Worker `HEALTHCHECK` |
| `src/proxy/Caddyfile` | Proxies `https://dashboard.localhost` and `https://{$DASHBOARD_ADDRESS}` |
