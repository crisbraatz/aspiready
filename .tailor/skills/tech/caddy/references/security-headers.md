# Security headers

Source pages: caddyserver.com/docs/caddyfile/directives/header, request_header, /docs/caddyfile/directives/handle; Angular security guide at https://angular.dev/best-practices/security.

## `header` directive facts

- `header` edits response headers (`request_header` edits request headers).
- Prefixes: none = set (overwrite); `+` add; `-` delete (wildcards allowed); `?` set only if absent; `>` set and defer.
- Operations run immediately, except `-`, `?`, `>` and any `match` condition, which are deferred until the response is sent. Use `?` for defaults that the Api may override, `>` to force a value after a proxied response wrote its own.
- `header Name "value"` inside a `handle` applies only to that route; keeping CSP per `handle` (via a snippet) avoids ordering surprises between a site-level `header` and a route-level one.

## Baseline for static content (Caddy owns)

```caddyfile
(security) {
	header {
		Content-Security-Policy {args[0]}
		X-Content-Type-Options nosniff
		Referrer-Policy strict-origin-when-cross-origin
		Permissions-Policy "camera=(), microphone=(), geolocation=(), payment=()"
		-Server
	}
}
```

| Header | Value | Note |
|---|---|---|
| `Content-Security-Policy` | see below | includes `frame-ancestors 'none'` |
| `X-Content-Type-Options` | `nosniff` | always |
| `Referrer-Policy` | `strict-origin-when-cross-origin` | choice of the project; any stricter value is fine |
| `Permissions-Policy` | deny what the app does not use | tune to features |
| `Strict-Transport-Security` | production only | see below |
| `X-Frame-Options` | omitted | `frame-ancestors 'none'` supersedes it in current browsers; add `X-Frame-Options DENY` only if legacy support is required |

## CSP for the Angular per-locale builds

Angular guide facts (https://angular.dev/best-practices/security):

- A minimal policy for a new app is `default-src 'self'; style-src 'self' 'nonce-...'; script-src 'self' 'nonce-...'`.
- Angular inserts inline styles and, when critical CSS inlining or subresource integrity is enabled, inline scripts. A nonce (`ngCspNonce` attribute on the root element, or the `CSP_NONCE` token) must be unique per request and unpredictable; with static hosting this needs edge substitution (a placeholder replaced per response), which Caddy does not do out of the box for static files.
- Options for static hosting without per-response nonces: (a) set `security.autoCsp: true` (hash-based `<meta>` CSP for scripts; styles must be set in the header; not valid with SSR); (b) set `optimization.styles.inlineCritical: false` and keep SRI off, which avoids inline scripts at some render cost, and allow `'unsafe-inline'` for `style-src` in the header.
- The guide does not mention `'unsafe-eval'`; AOT builds (required by `@angular/localize` per-locale builds) do not need it, so never add it.

Project default (no nonce infrastructure): option (b).

```caddyfile
import security "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'"
```

- `connect-src 'self'` suffices because the Api is same-origin. Add other origins explicitly (telemetry, fonts) only when used.
- `img-src data:` is for inline SVG/base64 icons; drop it if unused.
- `'unsafe-inline'` in `style-src` is the documented trade-off when nonces are not available; it does not weaken `script-src`.
- If `autoCsp` is adopted later, send in the header only the directives the meta tag cannot carry (`frame-ancestors`, `report-uri`, `sandbox`) plus `style-src`, and omit `script-src` and `default-src` from the header (guide).
- Nonce at the edge with Caddy: not documented in the pages read for this skill. A `{http.request.uuid}` style placeholder may exist but was not verified; do not use it without reading the placeholders reference.
- Trusted Types (`require-trusted-types-for 'script'; trusted-types angular`) is optional hardening from the guide; test with `ng serve` headers first (Angular recommends configuring `angular.json` `headers`).
- Use `Content-Security-Policy-Report-Only` first when tightening an existing policy.

## Route-specific CSP for /api/docs (Scalar)

Scalar loads scripts and styles that the app CSP forbids (inline bootstrap and sometimes a CDN script). Give it its own policy, only on that route and only where the route exists (local and staging):

```caddyfile
@docs path /api/docs /api/docs/*
handle @docs {
	header Content-Security-Policy "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; connect-src 'self'; frame-ancestors 'none'"
	reverse_proxy {$API_UPSTREAM:api:8080}
}
```

Adjust after checking the browser console for the exact violations (for example add the CDN host if the Scalar page loads from one). Keep `frame-ancestors 'none'`. If the Api sets its own CSP on the docs response, use `header >Content-Security-Policy "..."` (deferred, wins over upstream) or `header ?Content-Security-Policy` (default only) deliberately; decide one owner.

## Who owns what

| Response | Owner | Notes |
|---|---|---|
| Static SPA files (`/en/`, `/pt-BR/`, `/es/`) | Caddy | CSP, nosniff, Referrer-Policy, Permissions-Policy, HSTS (prod), cache headers |
| `/api/*` JSON | Api | The Api sets `Cache-Control: no-store` where needed, its own `X-Content-Type-Options`, ProblemDetails content types. Caddy must not add a CSP that breaks JSON clients (a CSP on JSON is harmless but useless). Do not duplicate headers; if both set one, the response will carry two values. |
| `/api/docs` | Api serves, Caddy adds route CSP | local and staging only |
| TLS, HSTS, HTTP to HTTPS redirect | Caddy | automatic HTTPS emits 308 redirects |
| CORS | none | same-origin; do not enable CORS in the Api for the SPA |
| Rate limiting | Api | Caddy supplies the real client IP (see `production.md`) |

To remove a header an upstream sets and Caddy should own: `header -Name` inside the same `handle` (deferred delete) then set it with `>`.

## HSTS only in production

HSTS pins a host to HTTPS in the browser and cannot be undone quickly, so it must not reach `localhost` or staging hosts that use an internal CA.

```caddyfile
(hsts) {
	header Strict-Transport-Security "max-age=31536000; includeSubDomains"
}
(no_hsts) {
}

{$SITE_ADDRESS:localhost} {
	import {$HSTS_SNIPPET:no_hsts}
	# ...
}
```

Set `HSTS_SNIPPET=hsts` only in the production environment. This relies on `{$VAR}` substitution before parsing and on an empty snippet being valid; run `caddy validate` to confirm. Start with a short `max-age` (for example 300) and raise it after verifying every subdomain serves HTTPS; add `preload` only after reading hstspreload.org requirements (not part of the Caddy docs).
