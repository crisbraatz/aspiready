# 20. Enforce code quality with analyzers, official editorconfigs and a zero-comment policy

Status: Accepted · 2026-12-01

## Context
Warnings must never accumulate, formatting must be predictable and the code should explain itself.

## Decision
.NET: `AnalysisLevel=latest-all`, `EnforceCodeStyleInBuild`, `TreatWarningsAsErrors`, Meziantou.Analyzer
3.0.344 and `dotnet format` in CI. The root `.editorconfig` is the official `dotnet new editorconfig`
template verbatim, followed by a single "Project policy" block that makes every style, code-quality and
naming rule an error. `CS1591` is suppressed and `GenerateDocumentationFile` is on. Angular: the official
Angular CLI 22.3 workspace `.editorconfig` verbatim in `src/web`, the official `.prettierrc` (print width 100,
single quotes, angular parser for HTML), ESLint 10.16.0 flat config with angular-eslint 22.8.0 and
typescript-eslint 8.74.0 where every rule is an error, and `@typescript-eslint/no-extraneous-class` with
`allowWithDecorator`. Comment policy: no comments anywhere in code (every .NET project, tests, Angular
TypeScript, HTML, styles, scripts) except XML documentation on Api Minimal API handlers and request/response
contracts that feed OpenAPI and Scalar. No analyzer detects comments, so the readability review enforces it.

## Alternatives
- Biome instead of ESLint and Prettier: rejected.
- Requiring XML documentation on every public member: rejected in favor of the zero-comment policy.

## Consequences
- Official templates are never hand-edited except for the appended policy block.
- Prettier formats only; ESLint owns correctness and style rules.
