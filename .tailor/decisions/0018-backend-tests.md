# 18. Test the backend with xUnit v3, Testcontainers and Respawn

Status: Accepted · 2026-12-01

## Context
Behavior depends on PostgreSQL, RabbitMQ and Valkey, so tests must run against the real services.

## Decision
A single `Aspiready.Tests` project mirroring `Features/<area>/<capability>/<operation>`, using
`xunit.v3.mtp-v2` 4.0.3 on Microsoft.Testing.Platform. Traits are `Unit` and `Integration` only; AppHost-level
tests through `Aspire.Hosting.Testing` 17.0.0 count as `Integration`. Integration tests use Testcontainers
4.17.0 (PostgreSQL, RabbitMQ, Valkey) shared per collection and `Microsoft.AspNetCore.Mvc.Testing`. Respawn
7.0.0 resets the platform and organization databases before each test, ignoring `__EFMigrationsHistory`,
together with Wolverine `ResetResourceState()` and a Valkey `FLUSHDB`. Assertions use native xUnit `Assert`;
NSubstitute 6.2.0 is used only for external boundaries (SMTP, clock). There are no architecture tests.

## Alternatives
- Several test projects: rejected in favor of one project that mirrors the features.
- Architecture-test libraries or reflection tests: rejected; boundaries are kept by visibility and review.

## Consequences
- Tests need a container runtime (Podman locally).
- Cross-organization tests create their own organization.
