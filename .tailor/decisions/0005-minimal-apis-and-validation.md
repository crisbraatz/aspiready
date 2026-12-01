# 5. Use Minimal APIs with boundary validation and FluentValidation in Core

Status: Accepted · 2026-12-01

## Context
Endpoints need a style that keeps HTTP concerns in Api and business logic in Core, with validation at both
levels and good OpenAPI output.

## Decision
ASP.NET Core Minimal APIs, one endpoint file per operation in `Api/Features/<area>/<capability>/<operation>`
mirroring Core. Route groups carry authorization, rate limiting and OpenAPI tags; handlers return
`TypedResults`. Boundary validation uses the native `AddValidation` of .NET 10. Core validation uses
FluentValidation 12.2.0 through `WolverineFx.FluentValidation` 6.66.1. Api calls Core through
`IMessageBus.InvokeAsync`.

## Alternatives
- MVC controllers: rejected as heavier than needed for one-operation endpoints.
- Wolverine.Http: rejected to keep HTTP in the standard ASP.NET Core model that Api owns.

## Consequences
- Api has no reference to EF Core; it only dispatches messages.
- Validation exists in two layers with distinct purposes (shape at the boundary, rules in Core).
