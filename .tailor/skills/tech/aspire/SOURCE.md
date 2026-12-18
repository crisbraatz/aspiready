# Source

- **Origin**: https://github.com/microsoft/aspire-skills
- **Owner**: Microsoft
- **License**: MIT (see `LICENSE`)
- **Pinned commit**: e529b608336cd41c1b1262aa76d00d9e4ef1bff8 (Release 0.0.6)
- **Date**: 2026-12-01
- **Stack version verified**: .NET Aspire `17.0.2` (verified `2026-12-18` against https://github.com/dotnet/aspire/releases — Docker Compose/Kubernetes publishers now target the stable `mcr.microsoft.com/aspire/dashboard:17.0` tag instead of nightly, and Windows DCP runs isolate MSBuild worker nodes to fix `MSB4166` across AppHost restarts)
- **Generated**: false

## Included skills

`aspire`, `aspire-orchestration`, `aspire-deployment`, `aspire-monitoring` (upstream `skills/<name>`).

## Excluded

- `evals/` folders (symlinks outside the skill and grader scripts not part of the guidance).

## Project precedence

- This project has **no ServiceDefaults project**. Host defaults (OpenTelemetry, health check registration,
  service discovery, HTTP resilience) live in `Core/Infrastructure` as `IHostApplicationBuilder`
  extensions; HTTP health endpoints are mapped in `Api`. Ignore any guidance that creates or references
  `Aspire.ServiceDefaults` or `IsAspireSharedProject`.
- Toolchain installation (Aspire CLI) follows the Tailor toolchain step with explicit user approval, never
  the install commands shown in these skills.
