# Source

- **Origin**: https://github.com/orval-labs/orval (folder `skills/orval`)
- **Owner**: Orval project (orval-labs)
- **License**: MIT (see `LICENSE`, Copyright (c) 2022-present Victor Bury)
- **Pinned commit**: 37bdce6f7542097d2835ebdc286cde89c050abdb (2026-11-30)
- **Date**: 2026-12-01
- **Generated**: false

## Included

`SKILL.md`, `angular.md`, `custom-http-clients.md` (Angular HttpClient mutator section is the relevant
part), `advanced-config.md`, `tooling-workflow.md`.

## Excluded

`tanstack-query.md`, `solid-start.md`, `hono.md`, `mocking-msw.md`, `zod-validation.md`.

## Local modifications

- `orval/SKILL.md`: removed the five reference-table rows linking to excluded files.

## Project precedence

- Use Angular functional interceptors (`HttpInterceptorFn`), not the class-based `HttpInterceptor` sample.
- Never store tokens in `localStorage`; the app uses same-origin `HttpOnly` cookies plus antiforgery.
- `httpResource` is not covered here; see `.tailor/skills/tech/orval/` (project integration skill).
