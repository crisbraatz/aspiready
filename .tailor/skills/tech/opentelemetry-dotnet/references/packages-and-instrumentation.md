# Packages and instrumentation

Sources: https://opentelemetry.io/docs/languages/dotnet/ , /libraries/ , /exporters/ , /getting-started/ ,
https://learn.microsoft.com/dotnet/core/diagnostics/observability-with-otel ,
https://github.com/open-telemetry/opentelemetry-dotnet-contrib (Runtime and EntityFrameworkCore READMEs),
https://www.npgsql.org/doc/diagnostics/tracing.html , https://www.npgsql.org/doc/diagnostics/metrics.html

Status: traces, metrics and logs are Stable for OpenTelemetry .NET; all officially supported .NET versions
are supported.

## .NET builds on platform APIs

`ILogger` (logs), `System.Diagnostics.Metrics.Meter` (metrics), `ActivitySource`/`Activity` (traces). OTel
collects and exports them, so libraries do not need OTel APIs. Library authors rely only on
`System.Diagnostics.DiagnosticSource`.

## Package table (what to install)

| Package | Purpose | Repository / status |
|---|---|---|
| `OpenTelemetry.Extensions.Hosting` | `AddOpenTelemetry()` for hosts | opentelemetry-dotnet (official core repo, stable per sample versions 1.19.x) |
| `OpenTelemetry.Exporter.OpenTelemetryProtocol` | OTLP exporter (`UseOtlpExporter`, `AddOtlpExporter`) | opentelemetry-dotnet core |
| `OpenTelemetry.Exporter.Console` | local debugging only | opentelemetry-dotnet core |
| `OpenTelemetry.Instrumentation.AspNetCore` | inbound HTTP spans and metrics | Microsoft Learn links its README to **opentelemetry-dotnet-contrib**; the opentelemetry.io page shows `--prerelease` install because semantic conventions are not stable (UNVERIFIED which versions are stable today; the Microsoft sample pins 1.19.0) |
| `OpenTelemetry.Instrumentation.Http` | outbound `HttpClient` spans (`AddHttpClientInstrumentation`) | same note (contrib repo, 1.19.0 in the Microsoft sample) |
| `OpenTelemetry.Instrumentation.Runtime` | GC, JIT, thread pool metrics (`AddRuntimeInstrumentation`) | contrib repo; README status table says Stable |
| `Npgsql.OpenTelemetry` | Npgsql traces (`AddNpgsql()`) | maintained by Npgsql, not by OpenTelemetry |
| `OpenTelemetry.Instrumentation.EntityFrameworkCore` | EF Core spans (`AddEntityFrameworkCoreInstrumentation`) | **contrib, Beta, prerelease**, conventions Experimental |

"Official only" policy for this project:
- Treat `OpenTelemetry.*` packages published by the OpenTelemetry organization as acceptable, but list each
  one built from `opentelemetry-dotnet-contrib` (all `OpenTelemetry.Instrumentation.*` above) and each
  prerelease package in the change description.
- Prefer native instrumentation where it exists: ASP.NET Core and `HttpClient` also emit metrics natively
  (meters `Microsoft.AspNetCore.Hosting`, `Microsoft.AspNetCore.Server.Kestrel`; the Microsoft sample adds them
  with `AddMeter`). Npgsql has its own tracing and metrics support.
- For EF Core with Npgsql: Npgsql's `AddNpgsql()` already traces commands at the driver level; adding
  `OpenTelemetry.Instrumentation.EntityFrameworkCore` is optional and duplicates spans (the EF README does not
  say whether Npgsql provides native instrumentation, UNVERIFIED). Start with Npgsql alone.
- Natively instrumented (no package): ASP.NET Core, .NET HttpClient (per opentelemetry.io libraries page),
  and others such as Azure SDK and MassTransit/NServiceBus (not used here).

## Registration reference

```csharp
namespace Core.Infrastructure.Observability;

using Npgsql;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;

public static class DatabaseTelemetry
{
    public static TracerProviderBuilder AddDatabaseTracing(this TracerProviderBuilder tracing)
    {
        return tracing.AddNpgsql();
    }

    public static MeterProviderBuilder AddDatabaseMetrics(this MeterProviderBuilder metrics)
    {
        // Meter name "Npgsql" is inferred from the dotnet-counters example (UNVERIFIED); confirm in the
        // PostgreSQL skill or the Npgsql docs before relying on it.
        return metrics.AddMeter("Npgsql");
    }
}
```

- Npgsql 9+: `NpgsqlDataSourceBuilder.ConfigureTracing(...)` offers `ConfigureCommandSpanNameProvider`,
  `ConfigureCommandFilter`, custom tags, disabling the time-to-first-read event and the physical connection
  open span. Using `CommandText` as the span name puts SQL text in traces; never include parameter values.
- Npgsql 10+ metrics: `db.client.operation.duration`, `db.client.connection.count`, `db.client.connection.max`,
  `db.client.operation.npgsql.*`. Pool name tag `db.client.connection.pool.name`; set
  `NpgsqlDataSourceBuilder.Name` for a readable pool name.
- Filtering instrumentation (for example skipping `/health` in ASP.NET Core traces): a `Filter` option exists on
  the ASP.NET Core instrumentation options (UNVERIFIED: the customizing-the-sdk page returned HTTP 503 when
  read). Alternative: `ShortCircuit()` on health endpoints and log category filters.
- Prefer `WithTracing`/`WithMetrics` on `services.AddOpenTelemetry()`; `Sdk.CreateTracerProviderBuilder()` is for
  non-hosted code.

## Unverified

- Exact stable versions of the instrumentation packages today.
- Whether `WithLogging()` on `AddOpenTelemetry()` is the preferred alternative to
  `builder.Logging.AddOpenTelemetry(...)` (the docs read use the latter).
