# Same-origin routing

Source pages: caddyserver.com/docs/caddyfile/directives/handle, handle_path, route, file_server, try_files, root, reverse_proxy, and /docs/caddyfile/matchers.

Goal: one origin. The browser loads the SPA and calls `/api/*` on the same host, so there is no CORS and cookies stay first-party.

## Layout assumption

Angular builds with `localize: true` produce one folder per locale, each with its own `index.html` and `<base href="/<locale>/">`:

```
/srv/www/en/index.html   (+ hashed js/css)
/srv/www/pt-BR/index.html
/srv/www/es/index.html
```

The Caddy site root is `/srv/www`; the locale is the first path segment, so `/pt-BR/orders/42` maps to the file `/srv/www/pt-BR/orders/42` (does not exist) and falls back to `/srv/www/pt-BR/index.html`. If the real output folder differs (for example `browser/`), mount it so the layout above holds; do not edit the Caddyfile per environment.

## Why `handle`, not `route`

Consecutive `handle` blocks are mutually exclusive: the first whose matcher matches runs and the rest are skipped; a `handle` without a matcher is the fallback. Directives inside each `handle` are still sorted into Caddy's default order. `route` keeps literal order and its blocks are not exclusive; its docs show a SPA with `reverse_proxy /api*` before `try_files`, but two `handle` blocks give the same result with less risk.

Do not use `try_files` at site level: it would rewrite `/api/anything` to an HTML file unless `reverse_proxy` ran first (that is why the `route` example exists).

## Full pattern

```caddyfile
{$SITE_ADDRESS:localhost} {
	root * {$WEB_ROOT:/srv/www}
	encode zstd gzip

	# 1. API (keeps the /api prefix; use handle_path only if the Api expects it stripped)
	handle /api/* {
		reverse_proxy {$API_UPSTREAM:api:8080}
	}

	# 2. One block per locale
	@en path /en /en/*
	handle @en {
		try_files {path} /en/index.html
		file_server
	}

	@ptbr path /pt-BR /pt-BR/*
	handle @ptbr {
		try_files {path} /pt-BR/index.html
		file_server
	}

	@es path /es /es/*
	handle @es {
		try_files {path} /es/index.html
		file_server
	}

	# 3. Everything else: locale selection (see locale-redirect.md)
	handle {
		redir /en{uri} 302
	}
}
```

Details:

- `path` matching is exact unless wildcards are used. `/en/*` does not match `/en`, so `/en` is listed separately (`/en /en/*` in one `path` matcher are OR-ed).
- `try_files {path} /en/index.html` tries the request path inside the site root and rewrites to the first existing file; if nothing exists, the last candidate is NOT automatic unless the policy says so. With the default `first_exist`, a missing last candidate means no rewrite; here the last candidate exists, so it is used. `first_exist_fallback` always rewrites to the last item even if it does not exist (documented).
- A request ending with `/` (`/en/`) is a directory candidate: `{path}` is kept and `file_server` serves the `index.html` inside (the default `index` list is `index.html index.txt`).
- `file_server` default root is `{http.vars.root}`, i.e. the site-wide `root` directive; `try_files` and `file_server` must share it, so set `root` once at site level (documented advice).
- Unknown asset paths (`/en/nope.js`) also receive `index.html` with status 200, which hides 404s. Refinement using documented pieces: keep `try_files` for extensionless paths only by routing on a matcher, for example:

```caddyfile
@enSpa {
	path /en/*
	not path_regexp \.[A-Za-z0-9]+$
}
rewrite @enSpa /en/index.html
```

  This rewrites only extensionless paths (SPA routes) and lets `file_server` return a real 404 for missing assets. Deep links to real files with dots in the router path are not expected in this app. Test before adopting: this skips the "serve file if exists" step for extensionless paths, which is fine because built folders do not contain extensionless files.
- `hide` in `file_server` is not a security boundary; do not rely on it to protect secrets, and do not mount anything sensitive into the web root.

## Scalar at /api/docs (local and staging only)

The Api serves Scalar under `/api/docs`; Caddy only proxies it. Restrict by environment at the Api (Scalar is mapped only local and staging), not in Caddy. Caddy's role is a relaxed CSP for this path only (see `security-headers.md`):

```caddyfile
@docs path /api/docs /api/docs/*
handle @docs {
	header Content-Security-Policy "<relaxed policy for Scalar>"
	reverse_proxy {$API_UPSTREAM:api:8080}
}

handle /api/* {
	reverse_proxy {$API_UPSTREAM:api:8080}
}
```

`@docs` must come before `/api/*` in the file. Caddy sorts `handle` blocks by matcher specificity (documented as the "directive sorting algorithm"), but write them in the intended order anyway. In production, the Api returns 404 for `/api/docs`; Caddy needs no special case. If an extra safety net is wanted in production only, answer `respond @docs 404` through a snippet imported by environment (see `production.md`).

## Reverse proxy to the Api

- Headers: Caddy preserves the client `Host`, sets `X-Forwarded-For` (appended), `X-Forwarded-Proto` and `X-Forwarded-Host`. The Api reads them via ForwardedHeaders with known proxies.
- Uploads/large bodies: no body size limit is set by default in Caddy; set limits in the Api (Kestrel) or with `request_body { max_size ... }` (directive exists in Caddy docs; not read for this skill, verify before use).
- Streaming responses (SSE): add `flush_interval -1` to the `reverse_proxy` block if events are buffered.
- Long-lived connections are cut at reload unless `stream_close_delay` is set.
- Active health checks (`health_uri`) make Caddy mark an unhealthy upstream down; with a single upstream clients then receive 503. Use them mainly when several replicas exist.
