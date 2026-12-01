# 19. Test the frontend with Vitest, Playwright and axe

Status: Accepted · 2026-12-01

## Context
The UI must be verified at component level, end to end and for accessibility.

## Decision
Vitest 5.1.2 through `@angular/build:unit-test` with jsdom 31.0.1, Angular `TestBed` and Material component
harnesses. Playwright 1.65.1 runs end-to-end tests against the real stack through Caddy HTTPS on the same
origin, without API mocks. `@axe-core/playwright` 4.14.1 checks WCAG 2.2 AA on every page and a violation
fails the test. Screenshots are taken at 390, 768, 1024 and 1440 pixels in light and dark themes. CI runs
the e2e suite for the three locale builds.

## Alternatives
- Jest or Karma: rejected in favor of the Angular-supported Vitest runner.

## Consequences
- `@angular/build:unit-test` needs at least one spec, so a smoke spec exists until real ones arrive.
- Caddy's local root must be trusted by Chromium in CI.
