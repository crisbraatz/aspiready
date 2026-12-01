# Production

Source pages: caddyserver.com/docs/automatic-https, /docs/caddyfile/options, /docs/caddyfile/directives/reverse_proxy, encode, header, /docs/caddyfile/directives/tls, /docs/running, /docs/conventions, hub.docker.com/_/caddy.

## Automatic HTTPS and ACME

Requirements for a public name (all from the documentation):

- A/AAAA records point to the server; ports 80 and 443 reachable from outside and bindable by Caddy (80 is needed for the HTTP challenge and redirects; also publish `443/udp` for HTTP/3).
- The data directory is writable and persistent (`/data`).
- The site address contains the real host name (no `http://` prefix, no wildcard unless DNS challenge is configured).
- Challenges: HTTP (80) and TLS-ALPN (443) are on by default; DNS challenge needs a DNS provider plugin and credentials and, when enabled, disables the other two by default.
- Issuers: Let's Encrypt first, then ZeroSSL; on failure Caddy backs off exponentially for up to 30 days. Use the staging CA while testing to avoid rate limits.

```caddyfile
{
	email {$ACME_EMAIL}
	# Staging/test environments only:
	# acme_ca https://acme-staging-v02.api.letsencrypt.org/directory
}

{$SITE_ADDRESS} {
	# no tls directive: ACME is the default
}
```

- `email` sets the ACME account email (global option; per site: `tls you@example.com`). Caddy may issue from another CA than the one that emails expiry notices.
- Do not use `tls internal` in production; browsers will not trust it.
- Behind a load balancer or CDN that terminates TLS and does not forward ports 80/443 to Caddy, ACME HTTP/TLS-ALPN challenges fail; in that case use the DNS challenge (plugin) or terminate TLS upstream and run Caddy on `http://` (then automatic HTTPS is off by design). Decide per environment; not covered further here.
- Several Caddy instances sharing one storage coordinate certificate management; a custom `storage` module (plugin) is needed for that. A single instance uses `/data`.

## Storage persistence

- Mount `/data` as a persistent volume (certificates, keys, ACME account, OCSP staples). Persisting `/config` is optional (last active config for `--resume`).
- Back up `/data` if re-issuing would hit rate limits; never commit it.
- Pin the image: `caddy:2.11.9` (tags `2.11`, `2`, `latest` exist; the Docker Hub page says never use `latest` in production). Pin the patch and upgrade deliberately.

## Real client IP and trusted proxies

Default behavior of `reverse_proxy`: Caddy sets or appends `X-Forwarded-For` and sets `X-Forwarded-Proto` and `X-Forwarded-Host`, and ignores inbound values for those headers unless the connecting peer is trusted. This prevents spoofing from clients.

- If Caddy is the edge (clients connect directly), no `trusted_proxies` is needed: the Api receives the real client address in `X-Forwarded-For`.
- If a CDN or load balancer sits in front of Caddy, trust only its ranges:

```caddyfile
{
	servers {
		trusted_proxies static {$TRUSTED_PROXIES}     # e.g. 203.0.113.0/24 2001:db8::/32
		client_ip_headers X-Forwarded-For             # default; listed headers are tried in order
		trusted_proxies_strict                        # parse right to left (since 2.8)
	}
}
```

  With `trusted_proxies`, Caddy parses the client IP from the listed headers (`{client_ip}`) and also keeps its append behavior for `X-Forwarded-For`. `private_ranges` is a documented shorthand (in the examples) for RFC 1918 and similar ranges; use it only when the proxy in front is on a private network.
- Never trust `0.0.0.0/0`: any client could then forge its IP, defeating rate limiting.
- To pass a different header to the Api, `reverse_proxy` accepts `header_up X-Real-IP {client_ip}` (documented placeholder `{client_ip}`; `{remote_host}` is the direct peer).
- The Api must trust Caddy and only Caddy: ASP.NET Core `ForwardedHeaders` with `KnownProxies` or `KnownNetworks` set to the Caddy container address/network (default loopback only is not enough in containers), `ForwardLimit` appropriate to the chain, and rate limiting after `UseForwardedHeaders`. This part is ASP.NET, not Caddy documentation; see the dotnet skill.

## Compression

```caddyfile
encode zstd gzip
```

- Default with `encode` alone is `zstd gzip`; zstd preferred when the client allows it.
- Skips responses that already have `Content-Encoding` or `Cache-Control: no-transform`; adds `Vary: Accept-Encoding`; default minimum length 512 bytes; default match covers text, JSON, JS, XML, SVG, WASM, fonts. Compression does not apply to already compressed images.
- `file_server { precompressed br zstd gzip }` serves `.br`/`.zst`/`.gz` sidecar files if the build emits them (Angular does not by default).
- For SSE through the proxy, `encode` streams `text/event-stream` immediately.
- Compression plus secrets in responses (BREACH): the Api should avoid reflecting secrets; not a Caddy concern.

## Cache headers

Angular production builds emit content-hashed filenames, so those files are immutable; `index.html` must always revalidate so new deployments are picked up.

```caddyfile
@hashed path_regexp hashed ^/(en|pt-BR|es)/.+-[A-Za-z0-9]{8}\.(js|css|woff2?|ico|svg|png|jpg|webp)$
@html path_regexp html ^/(en|pt-BR|es)(/|/index\.html)?$

header @hashed Cache-Control "public, max-age=31536000, immutable"
header @html   Cache-Control "no-cache"
```

- Verify the real hash pattern in the build output before relying on the regex (the file name format comes from the Angular builder, not Caddy docs).
- SPA deep links rewritten to `index.html` by `try_files` are matched by the path before the rewrite; the `header` directive runs early and sees the original path. For those, either put the `Cache-Control` inside each locale `handle` (`header Cache-Control "no-cache"` for non-hashed responses) or use the documented default operator `header ?Cache-Control "no-cache"` in the locale handles and set the immutable value only for `@hashed`.
- `header ?Name` sets only if absent (deferred). Use it for defaults.
- Never cache `/api/*` at Caddy (it does not cache by default); the Api sets its own `Cache-Control`.
- Do not copy the documented `max-age=3600` default example as a policy.

## Health checks

Three different things:

1. Caddy's own container health (orchestrator probe): a trivial route. Keep it cheap and unauthenticated.

```caddyfile
handle /health {
	respond "ok" 200
}
```

   The Docker image has no built-in `HEALTHCHECK` documented on its Docker Hub page; define the probe in the AppHost (HTTP on the container's port, or a TCP check) according to your orchestrator.
2. Active upstream checks (Caddy probing the Api): enabled by `health_uri` or `health_port`.

```caddyfile
reverse_proxy {$API_UPSTREAM:api:8080} {
	health_uri /health/ready
	health_interval 10s
	health_timeout 3s
	health_status 2xx
	health_passes 1
	health_fails 2
}
```

   Defaults: interval 30s, timeout 5s, status 200, passes 1, fails 1, method GET.
3. Passive checks: `fail_duration 30s` (any value above 0 enables), `max_fails 3`, `unhealthy_status 5xx`, `unhealthy_latency`, `unhealthy_request_count`.

Do not expose `/health/*` Api endpoints publicly unless intended; handle `/health/*` with `respond 404` before the `/api/*` proxy if the endpoints live outside `/api`. Since the Api's health route is probed by Caddy directly, it need not be routed through the public site at all.

## Graceful shutdown and reload

```caddyfile
{
	grace_period 15s
	shutdown_delay 5s
}
```

- `grace_period`: at config change or shutdown, new connections are refused, idle ones closed, and active requests get this long to finish; then they are forcibly terminated. Default is no limit (a stuck request can block shutdown forever), so set a bound shorter than the orchestrator's stop timeout (Docker stops with SIGTERM then SIGKILL after 10s by default; the Docker timeout is not documented by Caddy: align `grace_period` and the container stop timeout).
- `shutdown_delay` keeps serving normally for that long before the grace period starts; `{http.shutting_down}` is `true`, so a health route can start failing to take the instance out of rotation:

```caddyfile
@draining expression `{http.shutting_down}`
handle /health {
	respond @draining "draining" 503
	respond "ok" 200
}
```

  (`{http.shutting_down}` is documented under `shutdown_delay`; the CEL form above is an adaptation, verify it before use. Alternatively match with `vars`-free shorthand only if validated.)
- WebSockets are force-closed on reload unless `reverse_proxy { stream_close_delay <duration> }` is set; `stream_timeout` caps streaming connections.
- Reload without downtime: `caddy reload` (needs the admin endpoint), or `SIGUSR1` (since 2.11.0, only when started with `caddy run` and a config file). In Docker: `docker exec -w /etc/caddy <container> caddy reload`.
- The graceful-shutdown signal behavior for SIGTERM/SIGINT is not described on the pages read for this skill; `caddy run` handling of signals is covered by the command-line page under `caddy run` (not extracted). Treat SIGTERM handling as standard but test `docker stop` timing.

## Production Caddyfile checklist

- Real host in `SITE_ADDRESS`, `ACME_EMAIL` set, no `tls internal`, no `local_certs`.
- `/data` volume; ports 80, 443, 443/udp published.
- HSTS snippet enabled (see `security-headers.md`).
- `trusted_proxies` correct for the actual edge; Api `ForwardedHeaders` trusts only Caddy.
- `/api/docs` blocked at the Api; CSP for docs not applied.
- Admin API not published (`localhost:2019` inside the container only).
- `grace_period` set; image pinned to a patch version.
