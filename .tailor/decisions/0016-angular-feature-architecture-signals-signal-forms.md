# 16. Structure Angular by feature with signals and Signal Forms

Status: Accepted · 2026-12-01

## Context
The frontend should mirror the backend slices and stay simple without a heavy state library.

## Decision
`src/app/features/<area>/<capability>/`, `src/app/core/` (app and admin layouts, guards, CSRF and
ProblemDetails interceptors, per-tab organization context, theme, language), `src/app/shared/` and
`src/app/api/generated/`. Routes are lazy per area. State uses `signal`, `computed`, `resource` and
`httpResource` with feature services. Forms use Signal Forms, which are stable in Angular 22; API errors
(field and code) are mapped into the Signal Forms validation state.

## Alternatives
- NgRx SignalStore: rejected as unnecessary.
- Typed reactive forms: rejected in favor of Signal Forms.

## Consequences
- Fewer dependencies and one reactive model.
- Orval's Angular output and `httpResource` fit must be checked in the first feature.
