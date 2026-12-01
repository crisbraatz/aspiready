# OTLP exporter, resource, sampling, Aspire Dashboard

Sources: https://github.com/open-telemetry/opentelemetry-dotnet/tree/main/src/OpenTelemetry.Exporter.OpenTelemetryProtocol ,
https://opentelemetry.io/docs/languages/dotnet/exporters/ ,
https://opentelemetry.io/docs/languages/sdk-configuration/general/ ,
https://opentelemetry.io/docs/specs/semconv/resource/deployment-environment/ ,
https://opentelemetry.io/docs/specs/semconv/general/naming/ ,
https://learn.microsoft.com/dotnet/core/diagnostics/observability-otlp-example ,
https://aspire.dev/dashboard/standalone/ , https://aspire.dev/dashboard/configuration/ ,
https://learn.microsoft.com/dotnet/core/diagnostics/distributed-tracing-concepts

## OTLP exporter (.NET)

- Package `OpenTelemetry.Exporter.OpenTelemetryProtocol`. Default protocol gRPC, endpoint `localhost:4317`;
  `http/protobuf` default `localhost:4318`.
- With `AddOtlpExporter` and HTTP/protobuf the endpoint must include the signal path (`/v1/traces`,
  `/v1/metrics`, `/v1/logs`). The `UseOtlpExporter(protocol, baseUri)` overload appends it.
- `UseOtlpExporter()`: one call for logs, metrics, traces; once only; no mixing with `AddOtlpExporter`.
- Variables (all signals): `OTEL_EXPORTER_OTLP_ENDPOINT`, `_PROTOCOL` (`grpc` | `http/protobuf`), `_HEADERS`,
  `_COMPRESSION` (`none` | `gzip`), `_TIMEOUT`; mTLS (.NET 8+): `_CERTIFICATE`, `_CLIENT_CERTIFICATE`,
  `_CLIENT_KEY`. Per-signal overrides `OTEL_EXPORTER_OTLP_{LOGS|METRICS|TRACES}_*` work only with
  `UseOtlpExporter`.
- Batch tuning: `OTEL_BSP_*` (traces), `OTEL_BLRP_*` (logs), `OTEL_METRIC_EXPORT_INTERVAL`,
  `OTEL_METRIC_EXPORT_TIMEOUT`, `OTEL_EXPORTER_OTLP_METRICS_TEMPORALITY_PREFERENCE`,
  `OTEL_EXPORTER_OTLP_METRICS_DEFAULT_HISTOGRAM_AGGREGATION`.
- Precedence: values set in `OtlpExporterOptions` in code beat environment variables; keys are read through
  `IConfiguration`, so `appsettings.json` or the command line also work.
- If data does not arrive, enable SDK self-diagnostics to see export errors.

## Resource attributes

- `OTEL_SERVICE_NAME` (default `unknown_service`) overrides `service.name` in `OTEL_RESOURCE_ATTRIBUTES`
  (comma-separated `key=value`). In code: `ConfigureResource(r => r.AddService("name"))`.
- Environment: `deployment.environment.name` (Stable). Also set `service.version`.
- Suggested names: `aspiready-api`, `aspiready-worker` (project convention, not from docs).
- Aspire AppHost injects `OTEL_*` variables for projects it launches (local); in staging/production set them in
  the container environment.

## Semantic conventions and naming

- Follow https://opentelemetry.io/docs/specs/semconv/ for HTTP, database and messaging attributes, instead of
  inventing names. Attribute names: lowercase, dot namespaces, snake_case words.
- Custom attributes: prefix with the application name (`aspiready.organization.id`); never use OpenTelemetry
  namespaces; `otel.*` is reserved.
- Meters and instruments: `{company_or_app}.{component}.{measure}` lowercase dotted with underscores; units in
  UCUM; durations in seconds.
- Span naming guidance was not in the pages read (UNVERIFIED); keep names low-cardinality (operation names, not
  ids).

## Sampling

- `OTEL_TRACES_SAMPLER` default `parentbased_always_on`. `parentbased_traceidratio` plus
  `OTEL_TRACES_SAMPLER_ARG` (0 to 1, default 1.0 when unset) samples a fraction of root traces and follows the
  parent decision for children.
- .NET: collectors control sampling through `ActivityListener.Sample`; unsampled activities can cost under
  100 ns. In code, `SetSampler` on the tracer provider builder (UNVERIFIED in the pages read).
- Metrics and logs are not affected by trace sampling. Start with always-on at this scale (single VPS) and
  reduce only when the dashboard retention limits are hit.

## Aspire Dashboard

- Standalone image from aspire.dev: `mcr.microsoft.com/aspire/dashboard:latest`. The older Microsoft Learn OTLP
  example uses `mcr.microsoft.com/dotnet/aspire-dashboard:latest`; prefer the aspire.dev name and pin a tag in
  staging/production (tags UNVERIFIED).
- Ports in the container: 18888 UI, 18889 OTLP/gRPC, 18890 OTLP/HTTP (map host 4317 and 4318 locally).
- Frontend auth `Dashboard:Frontend:AuthMode`: `BrowserToken` (default), `OpenIdConnect`, `Unsecured`. The
  browser token appears in the container log as `login?t=<token>`; set `Dashboard:Frontend:BrowserToken` to a
  fixed secret for staging/production.
- OTLP auth `Dashboard:Otlp:AuthMode`: `ApiKey` | `ClientCertificate` | `Unsecured` (default `Unsecured`).
  `Dashboard:Otlp:PrimaryApiKey` is checked against header `x-otlp-api-key`. In environment variables replace
  `:` with `__` (for example `Dashboard__Otlp__AuthMode=ApiKey`). Shortcut variables:
  `ASPIRE_DASHBOARD_OTLP_ENDPOINT_URL`, `ASPIRE_DASHBOARD_OTLP_HTTP_ENDPOINT_URL`,
  `ASPIRE_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS` (turns all auth off; local development only).
- `Dashboard:Frontend:PublicUrl` is used for links when the dashboard is accessed through a proxy (Caddy).
- Telemetry limits (defaults): `MaxLogCount` 100,000, `MaxTraceCount` 100,000, `MaxMetricsCount` 50,000 per
  dimension, `MaxAttributeCount` 128; older data is dropped when exceeded. Persistence:
  `Dashboard:Data:PersistenceMode` (`None` default, `Run`, `Resume`) with a data directory; persisted telemetry
  can contain sensitive data, restrict the volume.
- The dashboard is a developer and short-term diagnostics tool, not long-term production monitoring.
- Behind Caddy: terminate TLS at Caddy, proxy UI traffic (Blazor Server uses WebSockets; check the Caddy skill
  `.tailor/skills/tech/caddy`); keep OTLP ports internal to the Docker network so Api and Worker send to
  `http://aspire-dashboard:18889` and nothing public reaches them. Whether to expose OTLP over Caddy: no.
  Proxy configuration details are UNVERIFIED in the pages read.
- Local Aspire: the dashboard starts with the AppHost; see `.tailor/skills/tech/aspire`.

## Secrets

- The OTLP API key and browser token are secrets: from the secret store or environment, never committed, never
  logged. Do not repeat them in logs or documentation.
