# Custom telemetry, logging, correlation, privacy, health checks

Sources: https://learn.microsoft.com/dotnet/core/diagnostics/distributed-tracing-instrumentation-walkthroughs ,
https://learn.microsoft.com/dotnet/core/diagnostics/metrics-instrumentation ,
https://learn.microsoft.com/dotnet/core/diagnostics/distributed-tracing-concepts ,
https://learn.microsoft.com/dotnet/core/extensions/logging/overview ,
https://learn.microsoft.com/dotnet/core/extensions/logging/source-generation ,
https://learn.microsoft.com/aspnet/core/host-and-deploy/health-checks ,
https://opentelemetry.io/docs/specs/semconv/general/naming/

## ActivitySource and Activity

- One static `ActivitySource` per component, unique hierarchical name (assembly or namespace based), optional
  version. Source name is based on the assembly that defines it.
- `StartActivity` returns `null` when nobody listens; use `activity?.SetTag(...)`. Use `Activity.IsAllDataRequested`
  to skip costly tag computation.
- Tags: key/value; OpenTelemetry semantic conventions give recommended names. Events are in-memory lists; for
  large volumes use logs. `SetStatus(ActivityStatusCode.Error, "message")` for failures (keep the message free
  of personal data). Kinds: Internal default; `Producer`/`Consumer` for messaging. Links for batch work
  (suggested limit 128).
- Do not create an activity in every method; only meaningful units of work.

```csharp
namespace Core.Features.Imports;

using System.Diagnostics;
using Core.Infrastructure.Observability;

public sealed class ImportRunner
{
    public async Task RunAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        using Activity? activity = AppTelemetry.ActivitySource.StartActivity("import.run");
        activity?.SetTag("aspiready.organization.id", organizationId.ToString());

        try
        {
            await Task.CompletedTask;
        }
        catch (Exception exception)
        {
            activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            throw;
        }
    }
}
```

## Meter and instruments

- Use `IMeterFactory` (registered by hosts since .NET 8) in DI code; the factory disposes meters and isolates
  tests. Static `Meter` only for non-DI code.
- Instruments: Counter (monotonic), UpDownCounter (sizes, in flight), Histogram (durations; prefer seconds as
  double), Gauge/ObservableGauge (current value), Observable* (callbacks must be fast and cached).
- Do not store `ObservableCounter` results in static fields that are never referenced (lazy static init).
- Histogram bucket advice: `InstrumentAdvice<T>` (`System.Diagnostics.DiagnosticSource` 9+, honored by the
  OpenTelemetry .NET SDK 1.10+) with `HistogramBucketBoundaries`; default OTel buckets are poor for sub-second
  values.
- Tags: lowercase dotted names; numeric/string values; stable meaning across metrics; keep combinations below
  about 1000 per instrument (less for histograms). Up to three inline tags are allocation free; use `TagList`
  for more.
- Test with `MetricCollector<T>` (`Microsoft.Extensions.Diagnostics.Testing`, UNVERIFIED package name; the type
  is `Microsoft.Extensions.Diagnostics.Metrics.Testing.MetricCollector<T>`).

## Logging

- Use `ILogger<T>` from DI; category is the fully qualified type name. Message templates with named
  placeholders (structured), never string interpolation (analyzer CA2254).
- Prefer `[LoggerMessage]` partial methods: no boxing, compile-time diagnostics. Constraints: `partial void`,
  no leading underscore in method or parameter names, no `params`/`ref struct`/`out`; static methods need the
  `ILogger` parameter (or extension `this ILogger`); instance methods use a field or (.NET 9+) a primary
  constructor `ILogger` parameter; omit `Level` to pass `LogLevel` dynamically.
- Levels: Information for general flow, Warning for unexpected non-failing events, Error for failed operations,
  Critical for needing immediate attention; Trace/Debug not in production.
- Scopes (`BeginScope`) carry shared data such as organization id; enable `IncludeScopes` on the OpenTelemetry
  logger options to export them.
- No asynchronous logging methods: queue and drain in the background if a sink is slow.
- Configure levels in `appsettings` under `Logging:LogLevel` (`Microsoft.AspNetCore` at `Warning` is the usual
  choice); levels can also come from environment variables with `__` separators.
- Redaction: `Microsoft.Extensions.Compliance.Redaction` and `Microsoft.Extensions.Telemetry` provide
  classification-based redaction for `[LoggerMessage]` parameters (`EnableRedaction`, `AddRedaction`,
  `SetRedactor`). Prefer not logging personal data at all; use redaction as a safety net.

## Correlation

- Default ID format is W3C Trace Context (.NET 5+): trace id (16 bytes) and span id (8 bytes); ASP.NET Core and
  `HttpClient` read and write `traceparent` headers automatically, so cross-service traces work without code.
- `Activity.Current` flows across async calls. `ILogger` captures the current activity, so exported logs carry
  trace and span ids and the dashboard links logs with traces.
- Wolverine propagates context across the broker with its own instrumentation (see the Wolverine skill).

## Privacy rules (project)

- Never put personal data in tags, baggage, scopes, log templates, exception messages or span names.
- Allowed identifiers: organization id (opaque), message type, operation names, outcome codes, counts.
- Do not log request or message bodies. Do not enable EF Core parameter capture or sensitive data logging in
  non-local environments.
- Telemetry stores (Aspire Dashboard persistence) may be inspected by operators: treat as logs with the same
  retention rules.

## Health checks

```csharp
namespace Api.Endpoints;

using Microsoft.AspNetCore.Diagnostics.HealthChecks;

public static class HealthEndpoints
{
    public static WebApplication MapHealth(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
        }).ShortCircuit();

        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("ready"),
        }).ShortCircuit();

        return app;
    }
}
```

- Register with `AddHealthChecks()`; tag dependency checks with `ready`. `AddDbContextCheck<TContext>()`
  (`Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore`) calls `CanConnectAsync` by default.
- Default status codes: Degraded returns 200, Unhealthy 503. Checks run per request; health publishers run on a
  schedule (default delay 5 s, period 30 s).
- Third-party `AspNetCore.Diagnostics.HealthChecks` (Xabaril) is not maintained by Microsoft; flag if used.
- RabbitMQ health check for Wolverine: not documented in the pages read (UNVERIFIED); rely on RabbitMQ
  Prometheus metrics (see the RabbitMQ skill) and Wolverine metrics.
