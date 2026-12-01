# 14. Publish OpenAPI with Scalar and generate clients with Orval

Status: Accepted · 2026-12-01

## Context
The Angular client must stay in sync with the API and developers need an interactive reference.

## Decision
`Microsoft.AspNetCore.OpenApi` 10.0.15 (OpenAPI 3.1) with `Microsoft.Extensions.ApiDescription.Server`
generates the document at build time; CI regenerates it and fails on drift. Orval 8.51.0 generates Angular
`HttpClient` services and types into `src/app/api/generated`, which is never hand-edited. Scalar
(`Scalar.AspNetCore` 3.4.0) serves the reference at `/api/docs` with a route-specific CSP and
`ApiReference:Enabled` per environment: local and staging on, production off (neither the document nor
Scalar is served in production). XML documentation on endpoint handlers and contracts feeds the document.

## Alternatives
- ng-openapi-gen 1.1: rejected in favor of Orval.
- Scalar in all environments behind platform-admin authentication, or fully open: rejected.

## Consequences
- The contract is code-first and verified in CI.
- Generated code is excluded from linting and formatting rules.
