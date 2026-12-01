# Serving and deploying locales

Sources:
- https://angular.dev/guide/i18n/deploy
- https://angular.dev/guide/i18n/merge

## Angular facts

- One build per locale; each in a subdirectory (`/en/`, `/pt-BR/`, `/es/`). `<base href>` is adjusted from `baseHref` + `subPath`; default `subPath` is the locale ID.
- A typical server reads `Accept-Language` and redirects `/` to a matching locale, falling back to the default language. Switching language is a navigation to another subdirectory.
- With `outputMode: "server"` (SSR), Angular performs `Accept-Language` redirection itself. With `outputMode: "static"` (prerender) there is no server; the host must redirect and serve per-locale not-found pages (declare a concrete `404` route; the `**` wildcard is not prerendered).
- The docs show Nginx (`map $http_accept_language` + `rewrite` + `try_files`) and Apache (`RewriteCond`) examples; no Caddy example (uncertain config below is project-derived).
- `ng serve` supports one locale at a time. Multiple locales or `localize: true` logs a warning and disables localization.

## Project: localization modes

### multi (default)

Build all three locales (`localize: true`). Same-origin Caddy serves the static output and decides the entry locale:

1. Request path already under `/en/`, `/pt-BR/` or `/es/`: serve it (SPA fallback to that locale's `index.html`).
2. Path `/` (or any path without a locale prefix): redirect (302) to the locale from the preference cookie, else best match of `Accept-Language`, else `en`.
3. Language switch in the app sets the preference cookie and navigates to the same route under the new prefix.

Illustrative Caddyfile (project pattern; not from Angular docs; verify syntax with `caddy validate` outside this skill's scope):

```caddy
:80 {
  root * /srv/app/browser
  encode zstd gzip

  @pt path /pt-BR /pt-BR/*
  @es path /es /es/*
  @en path /en /en/*

  handle @pt { try_files {path} /pt-BR/index.html; file_server }
  handle @es { try_files {path} /es/index.html;  file_server }
  handle @en { try_files {path} /en/index.html;  file_server }

  # no locale prefix: cookie, then Accept-Language, then en
  @cookiePt  header_regexp lang Cookie (^|;\s*)lang=pt-BR(;|$)
  @cookieEs  header_regexp lang Cookie (^|;\s*)lang=es(;|$)
  @cookieEn  header_regexp lang Cookie (^|;\s*)lang=en(;|$)
  @accPt header Accept-Language *pt*
  @accEs header Accept-Language *es*

  handle {
    redir @cookiePt /pt-BR/ 302
    redir @cookieEs /es/ 302
    redir @cookieEn /en/ 302
    redir @accPt /pt-BR/ 302
    redir @accEs /es/ 302
    redir /en/ 302
  }
}
```

Caveats: the cookie name (`lang` here), its attributes (Path=/, SameSite=Lax, 1 year, not HttpOnly if the app writes it) and the `Accept-Language` quality-value handling are project decisions; the simple `*pt*` match ignores q-values. Confirm against project memory. Preserve the original path and query when redirecting deep links if the project requires it (add `{uri}` handling).

API calls (`/api/...`) are proxied same-origin and are not locale-prefixed. Send the active locale as `Accept-Language` if the API localizes anything (decision for the API side).

### single

Build exactly one configured locale (`localize: ["pt-BR"]`, for example, chosen by configuration at build time). Caddy serves it at `/`: no detection, no cookie, no switcher. To serve from root, set that locale's `subPath` to `""` (documented for the source locale object; for entries in `locales`, `subPath` is also documented as configurable). `<base href>` becomes `/`.

## Build commands

```bash
ng build                                   # multi: localize true
ng build --configuration=production,pt-BR  # single locale
```

## Checklist

- Each locale folder has `index.html` with correct `lang` and `<base href>`.
- Deep link refresh works per locale (SPA fallback).
- Cache: hashed assets long-lived; `index.html` no-cache.
