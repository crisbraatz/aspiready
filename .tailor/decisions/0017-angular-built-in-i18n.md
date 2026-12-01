# 17. Use built-in Angular i18n with configurable single or multi language

Status: Accepted · 2026-12-01

## Context
The product supports English, Brazilian Portuguese and Spanish, and adopters may want one language only.

## Decision
`@angular/localize` with compile-time XLIFF translations and one build per locale under `/en/`, `/pt-BR/`
and `/es/` (the `pt-BR` locale uses the `pt` code with sub path `pt-BR`). Mode `multi` (default): Caddy
detects Accept-Language and the preference cookie and redirects; switching reloads. Mode `single`: one
locale build, no detection and no switcher. API error codes are translated through a compiled map of
`$localize` messages keyed by the ProblemDetails code; API validation messages and Worker e-mails are
localized on the server.

## Alternatives
- Transloco 8.4 and ngx-translate 18: rejected in favor of the built-in mechanism.

## Consequences
- Switching language reloads the page.
- CI builds and tests every locale.
