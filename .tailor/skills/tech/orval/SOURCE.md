# Source

- **Origin**: https://github.com/orval-labs/orval (folder `skills/orval`)
- **Owner**: Orval project (orval-labs)
- **License**: MIT (see `LICENSE`, Copyright (c) 2022-present Victor Bury)
- **Pinned commit**: 37bdce6f7542097d2835ebdc286cde89c050abdb (2026-11-30)
- **Date**: 2026-12-01
- **Stack version verified**: Orval `8.54.0` (verified `2026-12-18` against https://orval.dev/docs/guides/angular and https://github.com/orval-labs/orval)
- **Generated**: false

## Included

`SKILL.md`, `angular.md`, `custom-http-clients.md` (Angular HttpClient mutator section is the relevant
part), `advanced-config.md`, `tooling-workflow.md`.

## Excluded

`tanstack-query.md`, `solid-start.md`, `hono.md`, `mocking-msw.md`, `zod-validation.md`.

## Local modifications

- `orval/SKILL.md`: removed the five reference-table rows linking to excluded files.

## Project precedence

- **Config (`src/web/orval.config.ts`)**: `input.target` is `../Aspiready.Api/openapi/Aspiready.Api.json` (emitted at build time by `Microsoft.Extensions.ApiDescription.Server`); `output` uses `client: 'angular'`, `mode: 'tags-split'`, `target: 'src/app/api/generated'`, `schemas: 'src/app/api/generated/model'`, `clean: true`, `override: { header: false, angular: { retrievalClient: 'httpClient' } }`, and `hooks: { afterAllFilesWrite: 'prettier --write' }`.
- **Never hand-edit `src/app/api/generated/`**: regenerate with `npm run api:generate` after OpenAPI changes; CI enforces contract drift checks (modified and untracked files).
- **Angular interceptors**: use functional interceptors (`HttpInterceptorFn`) registered with `provideHttpClient(withInterceptors([...]))` for CSRF (`X-XSRF-TOKEN`) and RFC 9457 `ProblemDetails` handling, not class-based `HttpInterceptor`.
- **No `localStorage` tokens**: the app uses same-origin `HttpOnly` cookies (`__Host-aspiready-session`) plus antiforgery.
- **Signal `httpResource` option**: Orval `8.x` also supports `override.angular.retrievalClient: 'httpResource' | 'both'` for signal-first GET helpers (`httpResource` cannot use mutators that take `HttpClient` as an extra argument); Aspiready uses `'httpClient'` wrapped by feature services.
