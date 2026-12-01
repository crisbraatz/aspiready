# Locale redirect

Source pages: caddyserver.com/docs/caddyfile/matchers, /docs/caddyfile/directives/map, /redir, /handle, /docs/caddyfile/concepts (placeholders and environment variables).

Supported locales: `en` (default), `pt-BR`, `es`. Builds live under `/en/`, `/pt-BR/`, `/es/`.

## What Caddy supports natively for Accept-Language

Caddy has no Accept-Language directive or matcher. The documented building blocks are:

| Block | Use |
|---|---|
| `header_regexp` matcher (RE2 on a header field) | match a pattern in `Accept-Language` or `Cookie` |
| `header` matcher (exact, prefix `*x`, suffix `x*`, substring `*x*`) | cheap substring tests |
| `expression` matcher (CEL) | boolean logic over placeholders such as `{header.Accept-Language}` |
| `map` directive | derive a new placeholder from a regex on a source placeholder |
| `{cookie.name}` and `{header.Name}` shorthands | read a cookie or header at runtime |

Limits (state them in code comments):

- No parsing of q-values. `pt;q=0.1, en;q=0.9` is treated as text; regexes see order, not weights. Browsers send tags ordered by preference, so "first supported tag wins" is a good approximation, not RFC 9110 conformance.
- No language-range matching (`*`, `pt-BR` vs `pt-PT` fallback). The approach below maps any `pt*` to `pt-BR`, and any `es*` to `es`.
- A header like `Accept-Language: fr, de` matches nothing and falls to the default `en`.
- The first regex hit in the string decides; `q=0` exclusions are ignored.
- Regexes are RE2: no lookahead, no backreferences. Lazy quantifiers work.
- Evaluation order of `map` entries and of two `map` directives in one site is not spelled out on the docs page; the examples below assume file order. Verify with `curl` (tests below) when changing the Caddy version.

## Multi-language mode

Order of precedence: preference cookie, then Accept-Language, then `en`. The cookie is written by the Angular app when the user switches language (name `locale`, value one of `en`, `pt-BR`, `es`, `Path=/`, `SameSite=Lax`; this is app behavior, not Caddy).

```caddyfile
{$SITE_ADDRESS:localhost} {
	# ... api and locale handles as in same-origin-routing.md ...

	# 1. Cookie preference: only the three known values are accepted
	map {cookie.locale} {loc_cookie} {
		en    en
		pt-BR pt-BR
		es    es
		default ""
	}

	# 2. Accept-Language: first supported primary tag in the header (lowercased by case-insensitive regex)
	map {header.Accept-Language} {loc_al_tag} {
		~(?i)^(?:[^,]*,)*?\s*(en|pt|es)\b ${1}
		default ""
	}

	# 3. Primary tag to locale folder; default en
	map {loc_al_tag} {loc_al} {
		~(?i)^pt$ pt-BR
		~(?i)^es$ es
		default   en
	}

	# Paths that already carry a locale or belong to the Api are never redirected
	@unprefixed {
		method GET HEAD
		not path /en /en/* /pt-BR /pt-BR/* /es /es/* /api/* /health
	}
	@hasCookie expression `{loc_cookie} != ""`

	handle @unprefixed {
		header Vary "Cookie, Accept-Language"
		redir @hasCookie /{loc_cookie}{uri} 302
		redir /{loc_al}{uri} 302
	}

	handle {
		respond "Not found" 404
	}
}
```

Behavior:

- `/` becomes `/pt-BR/`; `/orders/42?x=1` becomes `/pt-BR/orders/42?x=1` (`{uri}` keeps path and query).
- Use 302 (temporary): the target depends on the request headers, so a permanent redirect would be cached wrongly. The `Vary` header tells caches that the redirect varies. (`redir` docs: `temporary` is 302, `permanent` is 301, 307/308 keep the method.)
- Only GET/HEAD are redirected; other methods fall to the final 404 handler, because the Api lives under `/api/*` and the SPA has no non-GET routes.
- `/pt-BR` without slash is served by the locale block (`path /pt-BR /pt-BR/*`).
- Add `/robots.txt`, `/favicon.ico` or similar to the `not path` list only if they are served from the web root instead of per-locale folders.

Uncertain points to verify once with `curl` after any Caddy upgrade:

1. A `map` whose source is another map's destination (`{loc_al_tag}`) works, relying on the replacer being updated in file order.
2. `${1}` in a regex map output expands to the capture group.
3. The unanchored `(?i)` flag after `~` works as RE2 syntax inside the Caddyfile token.

Fallback if (1) fails, using only `header_regexp` matchers (fixed priority en, pt, es instead of header order; also ignores q-values):

```caddyfile
@alPt header_regexp Accept-Language (?i)\bpt\b
@alEs header_regexp Accept-Language (?i)\bes\b
handle @unprefixed {
	redir @hasCookie /{loc_cookie}{uri} 302
	redir @alPt /pt-BR{uri} 302
	redir @alEs /es{uri} 302
	redir /en{uri} 302
}
```

Because `redir` sorts by default order and the first matching one responds, keep the four `redir` lines as above (all in one `handle`). If strict file order is required, wrap them in `route`.

## Test commands

```bash
curl -sI https://localhost/ -H 'Accept-Language: pt-BR,pt;q=0.9,en;q=0.8' | grep -i '^location'   # /pt-BR/
curl -sI https://localhost/ -H 'Accept-Language: fr,es;q=0.8'                | grep -i '^location'   # /es/
curl -sI https://localhost/ -H 'Accept-Language: de'                          | grep -i '^location'   # /en/
curl -sI https://localhost/x -H 'Cookie: locale=es' -H 'Accept-Language: pt' | grep -i '^location'   # /es/x
curl -sI https://localhost/x -H 'Cookie: locale=xx' -H 'Accept-Language: pt' | grep -i '^location'   # /pt-BR/x
```

(`-k` or a trusted local root is needed for the internal CA; see `local-https.md`.)

## Single-language mode

One locale is built and served at the root; there is no detection, no redirect and no locale folders in the URL. The Angular build for this mode uses `baseHref: "/"` (verify against the Angular build config; the Angular i18n skill covers the build).

```caddyfile
{$SITE_ADDRESS:localhost} {
	root * {$WEB_ROOT:/srv/www}
	encode zstd gzip

	handle /api/* {
		reverse_proxy {$API_UPSTREAM:api:8080}
	}

	handle {
		try_files {path} /index.html
		file_server
	}
}
```

Pick the mode at deploy time by mounting a different Caddyfile variant or, preferably, one file with an imported snippet chosen through `import {$LOCALE_MODE:multi}` where `(multi) { ... }` and `(single) { ... }` are defined in the same file. The `{$VAR}` substitution happens before parsing, so `import` receives a literal name. Test with `caddy validate`; do not rely on this beyond what the concepts page documents (snippets, `import`, `{$VAR:default}`).
