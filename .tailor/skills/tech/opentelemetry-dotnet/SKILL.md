---
name: opentelemetry-dotnet
description: Use when adding or reviewing OpenTelemetry in .NET 10 code - AddOpenTelemetry with tracing, metrics and logging, ASP.NET Core / HttpClient / runtime / Npgsql / EF Core instrumentation packages (and which are contrib or prerelease), the OTLP exporter configured by OTEL_* environment variables, resource attributes (service.name, deployment.environment.name), custom ActivitySource and Meter naming, semantic conventions, organization id tags without personal data, sampling, source-generated logging (LoggerMessage) and log/trace correlation, health checks, and the Aspire Dashboard OTLP endpoint (local and behind Caddy). Facts come from opentelemetry.io, the opentelemetry-dotnet repository, Microsoft Learn and aspire.dev; unconfirmed items are marked UNVERIFIED.
---

# OpenTelemetry for .NET

Docs: https://opentelemetry.io/docs/languages/dotnet/ (traces, metrics, logs are Stable),
https://learn.microsoft.com/dotnet/core/diagnostics/observability-with-otel , https://aspire.dev/dashboard/.
Depth in `references/`.

| Topic | Reference |
|---|---|
| Packages, official vs contrib, instrumentation setup | `references/packages-and-instrumentation.md` |
| OTLP env vars, resource, sampling, Aspire Dashboard | `references/exporter-resource-dashboard.md` |
| ActivitySource, Meter, logging, correlation, privacy, health checks | `references/custom-telemetry-and-logging.md` |

## Project context

- No ServiceDefaults project. Host defaults live in Core/Infrastructure as `IHostApplicationBuilder`
  extensions, called by both Api and Worker. Put OpenTelemetry setup there, once.
- Wolverine has its own instrumentation (`AddSource("Wolverine")`, `AddMeter("Wolverine*")`); read
  `.tailor/skills/tech/wolverine/references/observability.md` and register those names in the same builder.
- Aspire Dashboard: locally from the Aspire AppHost; in staging and production a standalone container behind
  Caddy. The dashboard is a developer visualization tool, not production monitoring (Microsoft docs).
- Npgsql traces/metrics: see `.tailor/skills/tech/postgresql-efcore-npgsql`.

## Decisions (prescriptive)

1. One shared extension, for example `AddObservability(this IHostApplicationBuilder builder)`, returning the
   builder. Api and Worker differ only in `service.name`.
2. Export with **OTLP only**, configured by environment variables, never hard-coded endpoints or keys.
3. Use official packages from the OpenTelemetry .NET repo first; flag every package from
   `opentelemetry-dotnet-contrib` or marked prerelease in the PR description (see the reference).
4. Instrument custom code with `System.Diagnostics.ActivitySource` and `Meter` (from `IMeterFactory`), not
   with OpenTelemetry-specific APIs. Register their names with `AddSource` / `AddMeter`.
5. Log with `ILogger` and `[LoggerMessage]` source generation; never string interpolation in templates.
6. Identify tenant context with the organization id (an opaque id), never names, emails or other personal data.
7. Sample in production only if volume demands it; keep parent-based decisions so traces stay complete.
8. Keep health endpoints out of traces and logs noise and never expose telemetry endpoints publicly.

## Minimal setup (shared host extension)

```csharp
namespace Core.Infrastructure.Observability;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

public static class ObservabilityExtensions
{
    public static TBuilder AddObservability<TBuilder>(this TBuilder builder, string serviceName)
        where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddSource(AppTelemetry.ActivitySourceName)
                .AddSource("Wolverine"))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter(AppTelemetry.MeterName)
                .AddMeter("Wolverine*"))
            .UseOtlpExporter();

        return builder;
    }
}
```

Notes on the snippet:
- `UseOtlpExporter()` registers the exporter for logs, metrics and traces, reads the `OTEL_EXPORTER_OTLP_*`
  variables, can be called once, and cannot be combined with signal-specific `AddOtlpExporter` calls
  (`NotSupportedException`). Whether it also exports the logs of `builder.Logging.AddOpenTelemetry` is
  UNVERIFIED in the pages read (the Microsoft sample calls `AddOtlpExporter` on the logging options instead);
  verify with the Aspire Dashboard that structured logs arrive.
- `IncludeFormattedMessage` and `IncludeScopes` come from the Microsoft OTLP sample.
- `AddHttpClientInstrumentation` and `AddAspNetCoreInstrumentation` come from the opentelemetry.io and
  Microsoft samples; `AddRuntimeInstrumentation` from the Runtime package README.
- Add `AddNpgsql()` (tracing, package `Npgsql.OpenTelemetry`) and the Npgsql meter per the PostgreSQL skill.

## Environment variables

```text
OTEL_SERVICE_NAME=aspiready-api
OTEL_RESOURCE_ATTRIBUTES=deployment.environment.name=staging,service.version=1.4.0
OTEL_EXPORTER_OTLP_ENDPOINT=http://aspire-dashboard:18889
OTEL_EXPORTER_OTLP_PROTOCOL=grpc
OTEL_EXPORTER_OTLP_HEADERS=x-otlp-api-key=<secret from secret store>
OTEL_TRACES_SAMPLER=parentbased_traceidratio
OTEL_TRACES_SAMPLER_ARG=0.25
```

- `OTEL_SERVICE_NAME` wins over `service.name` in `OTEL_RESOURCE_ATTRIBUTES`; default `unknown_service`.
- Default protocol is gRPC to `localhost:4317`; `http/protobuf` default port 4318. With `UseOtlpExporter()`
  and per-signal variables (`OTEL_EXPORTER_OTLP_TRACES_ENDPOINT` ...) are supported.
- The standalone Aspire Dashboard checks the API key in header `x-otlp-api-key`
  (`Dashboard:Otlp:AuthMode=ApiKey`, `Dashboard:Otlp:PrimaryApiKey`).
  Header format in `OTEL_EXPORTER_OTLP_HEADERS` is `key=value` (OTel convention; the .NET README page read
  did not specify it, UNVERIFIED).
- The environment attribute is `deployment.environment.name` (Stable in semantic conventions). The older
  `deployment.environment` name: UNVERIFIED whether the .NET SDK still maps it; use the `.name` form.

## Custom telemetry

```csharp
namespace Core.Infrastructure.Observability;

using System.Diagnostics;
using System.Diagnostics.Metrics;

public static class AppTelemetry
{
    public const string ActivitySourceName = "AspiReady.Core";
    public const string MeterName = "AspiReady.Core";

    public static readonly ActivitySource ActivitySource = new ActivitySource(ActivitySourceName, "1.0.0");
}

public sealed class ImportMetrics
{
    private readonly Counter<long> _imported;
    private readonly Histogram<double> _duration;

    public ImportMetrics(IMeterFactory meterFactory)
    {
        Meter meter = meterFactory.Create(AppTelemetry.MeterName);
        _imported = meter.CreateCounter<long>("aspiready.import.rows", unit: "{row}",
            description: "Rows imported");
        _duration = meter.CreateHistogram<double>("aspiready.import.duration", unit: "s",
            description: "Import duration");
    }

    public void Record(long rows, double seconds, string outcome)
    {
        _imported.Add(rows, new KeyValuePair<string, object?>("aspiready.import.outcome", outcome));
        _duration.Record(seconds);
    }
}
```

- ActivitySource: create once, static, hierarchical unique name, optional version. `StartActivity` can return
  `null` (no listener); always use `activity?.`. Use `using` to stop it. Do not add an activity per method.
- Meter: from `IMeterFactory` in DI code (static only for non-DI code); instrument names lowercase dotted with
  `_` between words, unit in UCUM (`s`, `{row}`), time in seconds as double. Histogram for durations.
- Tag names follow the same style; custom attributes are prefixed with the application name, never with
  OpenTelemetry namespaces (`otel.*` is reserved). Keep tag cardinality low (well under 1000 combinations per
  instrument); never tag metrics with ids of individual users or requests.

## Organization id, never personal data

- Allowed: opaque organization id (`aspiready.organization.id`), message type, outcome, status.
- Forbidden in tags, baggage, log templates, scopes, exception messages and span names: names, emails, phone
  numbers, addresses, tokens, free-text user input, SQL parameters.
- Prefer explicit `activity?.SetTag(...)` in the request/message pipeline over baggage. Baggage is propagated
  to downstream services (default propagators `tracecontext,baggage`) so anything in it leaves the process;
  converting baggage to span tags needs extra code (UNVERIFIED in the pages read).
- EF Core instrumentation can emit query parameters only when
  `OTEL_DOTNET_EXPERIMENTAL_EFCORE_ENABLE_TRACE_DB_QUERY_PARAMETERS` is set (default false): keep it off.

## Logging

```csharp
namespace Core.Features.Imports;

using Microsoft.Extensions.Logging;

public static partial class ImportLog
{
    [LoggerMessage(EventId = 1000, Level = LogLevel.Information,
        Message = "Import {ImportId} finished with {RowCount} rows for organization {OrganizationId}")]
    public static partial void ImportFinished(
        ILogger logger, Guid importId, int rowCount, Guid organizationId);
}
```

- Methods are `partial void`, names and parameters must not start with `_`; the first `ILogger`, `LogLevel`,
  `Exception` parameters are special; placeholders match parameter names case-insensitively.
- Unique `EventId` per message (the generator warns on duplicates). Use templates, not interpolation.
- Trace/log correlation: with W3C trace context (default in .NET 5+) the OpenTelemetry log record carries the
  current trace id and span id, so logs show next to traces in the dashboard. `Activity.Current` flows through
  async calls.
- Trace/Debug levels are for development; do not enable `Trace` in production (may contain sensitive data).

## Health checks

- `AddHealthChecks()` and `MapHealthChecks("/health/live")` (predicate `_ => false`) and
  `/health/ready` (tag `ready`), see https://learn.microsoft.com/aspnet/core/host-and-deploy/health-checks.
- Health checks run on each request; keep database probes cheap (`AddDbContextCheck` calls `CanConnectAsync`).
- Quiet the probe noise: log categories `Microsoft.AspNetCore.Diagnostics.HealthChecks` and
  `Microsoft.Extensions.Diagnostics.HealthChecks` at `Warning`, and `.ShortCircuit()` on the endpoint.
- Do not expose detailed health output publicly; use `RequireHost` plus authorization or keep it internal.

## Pitfalls

- Forgetting `AddSource` / `AddMeter`: custom activities and metrics are silently not exported.
- Calling `UseOtlpExporter()` together with `AddOtlpExporter` throws `NotSupportedException`.
- Exporting over HTTP/protobuf with a bare endpoint: with `AddOtlpExporter` the URL needs `/v1/traces` etc.;
  `UseOtlpExporter(protocol, baseUri)` appends the path (the parameterless form reads env vars).
- Unbounded metric tag values (ids, emails) blow up memory and cost.
- Anonymous Aspire Dashboard in staging/production: keep browser-token or OIDC and an OTLP API key; publish only
  through Caddy with authentication.
- Package versions: pin exact versions; instrumentation packages move with semantic conventions (prerelease).

## Release notes (1.21.0–1.22.0)

- **Target frameworks**: dropped `.NET 8.0` and `.NET 9.0`; supports `.NET 10.0`, `.NET 11.0`, `.NET Framework 4.6.2`, and `netstandard2.0`.
- **Hosting & config**: providers now initialize during `IHostedLifecycleService.StartingAsync` (capturing early startup telemetry from other hosted services); `OpenTelemetryLoggerOptions` binds from `Logging:OpenTelemetry` via source generators (AOT/trim compatible); Semantic Conventions updated to `1.45.0`.
- **Exporter & diagnostics**: OTLP truncates span status descriptions to the configured attribute length limit; experimental non-Windows disk retry throws `UnauthorizedAccessException` on overly permissive directories; 1.22.0 fixes `ForceFlush` race conditions on batch processors, `PeriodicExportingMetricReader` double collections, `RECORD_ONLY` span metrics, and multi-line self-diagnostics escaping (`otel-dotnet-*.log`).

## References

- [OpenTelemetry .NET Documentation](https://opentelemetry.io/docs/languages/dotnet/) — Version: 1.22.0 (Exporter/Hosting), 1.21.0 (Instrumentation.*) — Verified: 2026-12-18
- [open-telemetry/opentelemetry-dotnet Releases](https://github.com/open-telemetry/opentelemetry-dotnet/releases) — Version: 1.22.0 — Verified: 2026-12-18
- [Microsoft Learn — Observability with OpenTelemetry in .NET](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/observability-with-otel) — Version: .NET 10 — Verified: 2026-12-01
- [Aspire Dashboard Standalone & Configuration](https://aspire.dev/dashboard/standalone/) — Version: Aspire 17.0.x — Verified: 2026-12-01
- [Npgsql Diagnostics (Tracing & Metrics)](https://www.npgsql.org/doc/diagnostics/tracing.html) — Version: Npgsql 10.0.4 — Verified: 2026-12-01
