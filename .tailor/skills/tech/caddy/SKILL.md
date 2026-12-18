---
name: caddy
description: Use when writing or changing the project's Caddyfile (Caddy 2.11) for a same-origin Angular SPA plus ASP.NET Core API - /api reverse proxy, per-locale static builds (/en/, /pt-BR/, /es/) with try_files, locale redirect by cookie and Accept-Language, security headers and CSP, local internal CA (tls internal, caddy trust), production ACME, persisted /data volume, trusted_proxies so the Api sees the real client IP for rate limiting, encode, cache headers, health checks and graceful shutdown in the Aspire container resource.
---

# Caddy (2.11)

Caddy is the single public origin: it serves the Angular per-locale builds and proxies `/api/*` to the Api, so the browser never makes cross-origin calls (no CORS). The same Caddyfile flows through local, staging and production; only environment values change (`{$VAR:default}`). Image is pinned (docs: never use `:latest` in production), e.g. `caddy:2.11.9`.

Sources: see SOURCE.md. Depth lives in `references/`.

## Rules

1. One Caddyfile, parameterized with `{$VAR:default}` (substituted before parsing). Never fork the file per environment.
2. Route with `handle` blocks (mutually exclusive, first match wins, a matcher-less `handle` is the fallback). Use `route` only when execution order must be literal. Use `handle_path` only when the prefix must be stripped (the Api keeps `/api`, so use `handle`).
3. The `/api/*` handle comes first conceptually; `/api` must never fall into an SPA `try_files` fallback.
4. Security headers are owned by Caddy for static content; the Api owns its own per-response headers (see `references/security-headers.md`). HSTS only in production.
5. The data directory `/data` is a persistent volume. Losing it loses ACME account, certificates and the local CA root.
6. Client IP: Caddy sets `X-Forwarded-For`/`-Proto`/`-Host` itself and ignores inbound values unless the sender is in `trusted_proxies`. The Api trusts Caddy only (ForwardedHeaders with known proxies).
7. Run `caddy fmt --overwrite` and `caddy validate --config <path>` before committing (CLI commands documented at caddyserver.com/docs/command-line).
8. Do not invent directives. If a behavior is not in the documentation, say so in a comment and test it.

## Reference map

| Need | File |
|---|---|
| `/api/*` proxy, locale static builds, `/api/docs` | `references/same-origin-routing.md` |
| Redirect `/` by cookie then Accept-Language; single-language mode | `references/locale-redirect.md` |
| CSP for Angular, other headers, who owns what | `references/security-headers.md` |
| `tls internal`, persisted `/data`, trusting the root, `ng serve` HMR | `references/local-https.md` |
| ACME, client IP, compression, caching, health, shutdown | `references/production.md` |

## Caddyfile concepts (short)

- Structure: optional global options block first, then snippets, then site blocks. Directives live only in site blocks (nesting is allowed only inside `route`, `handle`, `handle_path`).
- Site address with a hostname or IP turns on automatic HTTPS; `http://` prefix turns it off. `localhost` and IPs get certificates from the local CA; public names from ACME (Let's Encrypt, then ZeroSSL).
- Matchers: first argument after a directive: `*`, a path (`/api/*`), or a named matcher `@name`. Matchers in a set are AND-ed. `path` is exact and case-insensitive unless it has `*`; `/foo*` matches `/foo`, `/foo/`, `/foobar`; `/foo/*` matches neither `/foo` nor `/foobar`.
- Placeholders `{host}`, `{path}`, `{uri}`, `{query}`, `{header.Name}`, `{cookie.name}`, `{client_ip}`, `{remote_host}`, `{vars.x}`, `{re.name.1}` are runtime; `{$VAR}` is parse time; `{env.VAR}` runtime (not allowed everywhere).
- Directive order: Caddy sorts handler directives into a fixed order; order in the file only matters inside `route`. For example `redir` sorts before `file_server`.
- Snippets: `(name) { ... }` and `import name args...`; arguments are `{args[0]}`.

## Global options (recommended base)

```caddyfile
{
	# Admin API stays on its default localhost:2019 inside the container:
	# `caddy reload` and `caddy trust` need it. Never publish port 2019.
	admin localhost:2019

	# ACME account email (production/staging only; see production.md)
	email {$ACME_EMAIL:admin@example.com}

	# Finish in-flight requests before stopping or reloading (default: no limit)
	grace_period 15s

	servers {
		# Trust forwarded client IP only from these sources (none trusted by default)
		trusted_proxies static {$TRUSTED_PROXIES:private_ranges}
		client_ip_headers X-Forwarded-For
		trusted_proxies_strict
	}
}
```

- `admin off` disables the endpoint and makes reloads impossible without a restart; `caddy trust` also needs it.
- `trusted_proxies` and `client_ip_headers` live inside `servers { }`. Only the `static` source ships built in; `private_ranges` is accepted as a shorthand in the documented examples.
- `trusted_proxies_strict` (since 2.8) parses forwarded headers right to left; use it when the proxy in front appends addresses.
- `servers { timeouts { read_header 10s ... idle 2m } }` and `protocols h1 h2 h3` (default) tune the listener. Leave defaults unless a measured problem exists.
- `local_certs` issues every site from the internal CA (a development toggle); `acme_ca <url>` points all sites at another ACME directory (e.g. Let's Encrypt staging); `skip_install_trust` stops Caddy from installing its root into system/Java/Firefox trust stores (useful in containers).
- `storage file_system /path` is the default backend; custom backends are needed only to share certificates across several Caddy instances.
- `shutdown_delay 30s` keeps serving normally for that long before the grace period starts; `{http.shutting_down}` is `true` meanwhile so health checks can fail early.

## Skeleton Caddyfile

```caddyfile
{
	email {$ACME_EMAIL:admin@example.com}
	grace_period 15s
	servers {
		trusted_proxies static {$TRUSTED_PROXIES:private_ranges}
		trusted_proxies_strict
	}
}

(security) {
	header {
		X-Content-Type-Options nosniff
		Referrer-Policy strict-origin-when-cross-origin
		Permissions-Policy "camera=(), microphone=(), geolocation=()"
		Content-Security-Policy {args[0]}
		-Server
	}
}

(locale_app) {
	@{args[0]} path /{args[0]} /{args[0]}/*
	handle @{args[0]} {
		import security "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'"
		root * {$WEB_ROOT:/srv/www}
		try_files {path} /{args[0]}/index.html
		file_server
	}
}

{$SITE_ADDRESS:localhost} {
	encode zstd gzip

	handle /health {
		respond "ok" 200
	}

	handle /api/* {
		reverse_proxy {$API_UPSTREAM:api:8080} {
			health_uri /health/ready
			health_interval 10s
		}
	}

	import locale_app en
	import locale_app pt-BR
	import locale_app es

	# "/" and non-prefixed paths: see references/locale-redirect.md
	handle {
		redir /en{uri} 302
	}
}
```

Notes on the skeleton:

- Named matchers inside snippets with `{args[0]}` in the matcher name (`@pt-BR`) are plausible but not shown in the docs; verify with `caddy validate`, or write the three blocks out by hand if validation complains.
- `root * /path` and `root /path` are both accepted (the wildcard became optional in 2.8.0).
- `try_files {path} /<locale>/index.html` rewrites to the locale `index.html` only when the exact file does not exist. Requests for a missing asset (`/en/nope.js`) also get `index.html` with status 200; see the routing reference for the refinement.
- `-Server` removal uses the documented `-` delete operator (deferred); the docs page has no example removing `Server`, so confirm in the response.

## Request matchers used by this project

```caddyfile
@api path /api/*
@docs path /api/docs /api/docs/*
@hashed path_regexp hashed ^/(en|pt-BR|es)/.+-[A-Za-z0-9]{8}\.(js|css|woff2?)$
@notLocale not path /en /en/* /pt-BR /pt-BR/* /es /es/* /api/*
@viaCookie header_regexp Cookie (?:^|;\s*)locale=(en|pt-BR|es)(?:;|$)
@ws header Connection *Upgrade*
@api_or_docs expression `{path}.startsWith("/api/")`
```

- `path_regexp` uses RE2 against the decoded path; one regexp per named matcher; captures are `{re.<name>.<n>}`.
- `header_regexp [<name>] <field> <regexp>` (name optional since 2.8.0); captures `{re.<name>.<n>}`.
- There is no dedicated cookie matcher; use `header_regexp Cookie ...` or the `{cookie.name}` placeholder (with `map` or `expression`).
- `expression` takes one CEL expression per set; placeholders are preprocessed; `header({...})`, `header_regexp(...)`, `path(...)`, `path_regexp(r'...')` exist as CEL functions.
- `not` negates one matcher or a block of AND-ed matchers.

## reverse_proxy quick facts

```caddyfile
reverse_proxy {$API_UPSTREAM:api:8080} {
	# Active health checks (enabled by health_uri or health_port)
	health_uri /health/ready
	health_interval 10s       # default 30s
	health_timeout 3s         # default 5s
	health_status 2xx         # default 200
	# Passive (enabled when fail_duration > 0)
	fail_duration 30s
	max_fails 3
	unhealthy_status 5xx

	transport http {
		dial_timeout 3s       # default 3s
		keepalive 2m          # default 2m; keep below the upstream's keepalive
		# versions 1.1 2      # default
	}
}
```

- Caddy passes incoming headers (including `Host`) through, but sets/appends `X-Forwarded-For` and sets `X-Forwarded-Proto` and `X-Forwarded-Host`; inbound values for these are ignored unless the peer is in `trusted_proxies`.
- WebSockets work without configuration. They are force-closed on config reload unless `stream_close_delay` is set (e.g. `5m`).
- `header_up [+|-]Field value` edits upstream request headers; `header_down` edits responses.
- The default `lb_policy` is `random`; with one upstream it is irrelevant.
- `flush_interval -1` is low-latency flushing (needed for server-sent events through the proxy if they stall; verify first).
- HTTPS upstream: `reverse_proxy https://host` enables TLS automatically; `tls_insecure_skip_verify` is never for production.

## Docker / Aspire notes

- Official image on Docker Hub (`caddy`): volumes `/data` (critical: certificates and keys) and `/config` (optional); ports 80, 443 and `443/udp` (HTTP/3). The default config only listens on 80 and serves `/usr/share/caddy`.
- Mount the folder containing the Caddyfile at `/etc/caddy` (the file is `/etc/caddy/Caddyfile`); do not mount a single file there, because editors that change the inode leave the container with stale content until it is recreated.
- Static files at `/srv` or a path set through `{$WEB_ROOT}`.
- Inside a container `localhost` is the Caddy container; proxy to the service name (`api:8080`). In Aspire the AppHost injects the upstream address through an environment variable consumed as `{$API_UPSTREAM}`.
- Reload without downtime: `docker exec -w /etc/caddy <container> caddy reload`; since 2.11.0 `SIGUSR1` also reloads when Caddy was started with `caddy run` and a config file.

## Checklist before merging a Caddyfile change

1. `caddy fmt --diff` is clean and `caddy validate` passes.
2. `/api/*` never reaches `try_files`; unknown `/api/x` returns the Api's 404, not HTML.
3. `curl -I https://host/en/` shows `Content-Security-Policy`, `X-Content-Type-Options`, no `Strict-Transport-Security` outside production.
4. Hashed assets: `Cache-Control: ... immutable`; `index.html`: `no-cache`.
5. `/data` is a volume; restart does not re-issue certificates.
6. The Api logs the real client IP, not the Caddy container IP, and rate limiting keys on it.

## References

- [Caddy Documentation — Caddyfile Concepts, Matchers & Directives](https://caddyserver.com/docs/caddyfile/concepts) — Version: Caddy 2.11.9 — Verified: 2026-12-01
- [Caddy Documentation — Automatic HTTPS & Global Options](https://caddyserver.com/docs/automatic-https) — Version: Caddy 2.11.9 — Verified: 2026-12-01
- [Caddy Documentation — `reverse_proxy`, `file_server`, `header`, `try_files`](https://caddyserver.com/docs/caddyfile/directives/reverse_proxy) — Version: Caddy 2.11.9 — Verified: 2026-12-01
- [Angular Security Best Practices (CSP)](https://angular.dev/best-practices/security) — Version: Angular 22 — Verified: 2026-12-01
- Full URL list: `SOURCE.md`.
