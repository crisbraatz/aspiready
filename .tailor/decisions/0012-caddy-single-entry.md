# 12. Use Caddy as the single same-origin HTTPS entry

Status: Accepted · 2026-12-01

## Context
Cookie sessions, passkeys and CSP are simplest with one origin, and every environment needs HTTPS.

## Decision
Caddy 2.11.9 (digest-pinned) is the only entry in every environment. It serves the Angular builds under
`/en/`, `/pt-BR/` and `/es/`, proxies `/api` to Api, redirects by Accept-Language and preference cookie in
multi mode, and sets security headers centrally (Api owns response-dependent ones; HSTS only in production).
Locally it listens on `0.0.0.0:443` with its internal CA (trusted once on the host) and answers only
`*.localhost` names, so the bookmarks are `https://localhost`, `https://dashboard.localhost`,
`https://rabbitmq.localhost`, `https://rustfs.localhost` and `https://mailpit.localhost`; the local proxy
forwards to `ng serve`. In staging and production it uses ACME with Let's Encrypt.

## Alternatives
- Using the ASP.NET Core development certificate behind Caddy locally: rejected for inconsistency with
  deployed environments.
- Port 8443 locally: rejected for port-less bookmarks.

## Consequences
- Local access is reachable from the local network; only the tools' own logins protect the tools.
- Linux rootless Podman needs `net.ipv4.ip_unprivileged_port_start=443`.
