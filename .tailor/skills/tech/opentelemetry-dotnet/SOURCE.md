# Source

- **Origin URLs read** (official documentation, fetched 2026-12-01):
  - https://opentelemetry.io/docs/languages/dotnet/
  - https://opentelemetry.io/docs/languages/dotnet/getting-started/
  - https://opentelemetry.io/docs/languages/dotnet/libraries/
  - https://opentelemetry.io/docs/languages/dotnet/exporters/
  - https://opentelemetry.io/docs/languages/dotnet/traces/getting-started-aspnetcore/
  - https://opentelemetry.io/docs/languages/sdk-configuration/general/
  - https://opentelemetry.io/docs/specs/semconv/resource/deployment-environment/
  - https://opentelemetry.io/docs/specs/semconv/general/naming/
  - https://github.com/open-telemetry/opentelemetry-dotnet/tree/main/src/OpenTelemetry.Exporter.OpenTelemetryProtocol
  - https://github.com/open-telemetry/opentelemetry-dotnet-contrib/tree/main/src/OpenTelemetry.Instrumentation.Runtime
  - https://github.com/open-telemetry/opentelemetry-dotnet-contrib/tree/main/src/OpenTelemetry.Instrumentation.EntityFrameworkCore
  - https://learn.microsoft.com/en-us/dotnet/core/diagnostics/observability-with-otel
  - https://learn.microsoft.com/en-us/dotnet/core/diagnostics/observability-otlp-example
  - https://learn.microsoft.com/en-us/dotnet/core/diagnostics/distributed-tracing-instrumentation-walkthroughs
  - https://learn.microsoft.com/en-us/dotnet/core/diagnostics/distributed-tracing-concepts
  - https://learn.microsoft.com/en-us/dotnet/core/diagnostics/metrics-instrumentation
  - https://learn.microsoft.com/en-us/dotnet/core/extensions/logging
  - https://learn.microsoft.com/en-us/dotnet/core/extensions/logging/source-generation
  - https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/health-checks
  - https://aspire.dev/dashboard/standalone/
  - https://aspire.dev/dashboard/configuration/
  - https://www.npgsql.org/doc/diagnostics/tracing.html
  - https://www.npgsql.org/doc/diagnostics/metrics.html
  - https://github.com/open-telemetry/opentelemetry-dotnet/releases (1.21.0 and 1.22.0 release notes, verified 2026-12-18)
  - Not readable: https://github.com/open-telemetry/opentelemetry-dotnet/blob/main/docs/trace/customizing-the-sdk/README.md (HTTP 503)
  - Project cross-reference (local): `.tailor/skills/tech/wolverine/references/observability.md`
- **Owner**: OpenTelemetry project (CNCF); Microsoft (.NET, ASP.NET Core, Aspire); Npgsql project
- **License of the generated text**: MIT (generated for this project from public docs)
- **Documentation version**: OpenTelemetry .NET 1.22.0 (Exporter, Hosting) and 1.21.0 (Instrumentation.*), .NET 10 /
  ASP.NET Core 10 docs, Aspire Dashboard 17.0.1 docs
- **Date**: 2026-12-18
- **Generated**: true
- **generatedFrom**: the URLs listed under Origin URLs read

## Notes

- Pages were read through a summarizing fetcher, not as raw markdown. Items the pages did not state are
  marked UNVERIFIED (stable instrumentation versions, `WithLogging`, `Filter` and `SetSampler` options, span
  naming guidance, OTLP header format, proxy configuration for the dashboard, Npgsql meter name).
- Microsoft states the instrumentation READMEs live in opentelemetry-dotnet-contrib; this skill flags them
  as contrib per the project rule.
- No content copied from paid or community skills.
