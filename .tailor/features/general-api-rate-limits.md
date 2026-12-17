# General API rate limits and connection sizing

Delivered 2026-12-16 · `tailor-add-feature`

## Problem

Only 23 operations had limits (sign-in, recovery, invitations, changes). Reads, session and account endpoints had
none, so any script could call the API without pause, and a new endpoint was unprotected unless someone remembered
to add a policy. Loading the sign-in page spent the `SignIn` budget. Each organization database had a pool of 5
connections and PostgreSQL ran with its default `max_connections` of 100, with no budget for many organizations.
The declared volume (10k accounts, a few hundred organizations, 50 requests per second) no longer matched the target.

## Solution

A middleware applies three general layers to every `/api` request, on top of the existing per-operation
policies: per trusted client address (anonymous limit and a ceiling), per account, and per organization counting
only authorized members. Every new endpoint is limited unless it is explicitly excluded (ADR 0028). When Valkey is
down or hanging, the general layers count in memory per instance; security policies keep answering 503. The web
shows one discreet global notice with a countdown. Connections are budgeted for the new target: 100,000 accounts,
100 organizations and 200 requests per second at peak.

## Flow

1. Each `/api` request passes, in order: the anonymous limit (no session) or the account limit (session), plus the
   address ceiling; then, for `/api/organizations/{id}/...`, the organization limit, looked up only after the first
   layers allowed the request and only for active members of an active organization.
2. A rejected request answers `429 rateLimit.general` with `Retry-After` (the largest wait among the rejecting
   layers). Specific policies still apply; whichever trips first answers.
3. Health checks, the API reference and the OpenAPI document are excluded through endpoint metadata.
4. Valkey disconnected → in-memory counters at once; a command error or timeout → in-memory counters for 5 s before
   Valkey is tried again. One warning on entering, one information line on leaving, no addresses logged. Before the
   installation secret exists, the address layers count in memory.
5. The sign-in page asks for passkey options under its own `SignInOptions` policy; only real attempts spend
   `SignIn`.
6. The web interceptor feeds a global notice ("Too many requests at once. You can continue in m:ss.") at the top of
   the app and admin content and above the signed-out card. It is announced politely, never takes focus, hides
   while a page shows its own rate-limit notice and never retries.

## Acceptance criteria

| # | Criterion | Tests |
|---|---|---|
| AC1 | Anonymous requests over 120/min per trusted address answer `429 rateLimit.general` with `Retry-After`; a spoofed `X-Forwarded-For` does not change the address. | `GeneralRateLimitTests.cs`; `ClientAddressPartitionTests.cs` |
| AC2 | Over 2,400/min per address, signed in or not, answers `429`. | `GeneralRateLimitTests.cs` |
| AC3 | Over 600/min per account answers `429`; another account on the same address is unaffected. | `GeneralRateLimitTests.cs` |
| AC4 | Organization routes over 6,000/min summed over members answer `429` for that organization only; outsiders and blocked members are not counted. | `GeneralOrganizationRateLimitTests.cs` |
| AC5 | General and specific limits apply together. | `GeneralAndSpecificRateLimitTests.cs` |
| AC6 | Health checks, the API reference and the OpenAPI document are neither counted nor limited. | `GeneralRateLimitTests.cs`; `GeneralRateLimitOpenApiTests.cs` |
| AC7 | With Valkey down or timing out, general limits count in memory with the same values; security policies answer 503; readiness is degraded; one warning without personal data. | `GeneralRateLimitFallbackTests.cs`; `LocalGeneralRateLimiterTests.cs`; `ValkeyRateLimitTests.cs` |
| AC8 | The four limits and the window are configurable and validated at startup; `docs/deploy.md` documents them. | `RateLimitingOptionsTests.cs` |
| AC9 | The web shows the global notice with countdown in en, pt-BR and es, announced, without duplicates and without retry. | `general-rate-limit.spec.ts`; `general-rate-limit-interceptor.spec.ts`; `general-rate-limit-notice.spec.ts`; e2e `shell/general-rate-limit.spec.ts` |
| AC10 | Loading the sign-in page does not spend the `SignIn` budget. | `SignInOptionsRateLimitTests.cs` |
| AC11 | `max_connections=800` in the deploy, organization pool 3, and a worst-case test for 100 organizations. | `ConnectionBudgetTests.cs`; verified with `SHOW max_connections` in the e2e stack |
| AC12 | `project.md` declares 100,000 accounts, 100 organizations and 200 requests per second at peak. | `project.md` |
| AC13 | No e-mails, names or tokens in limit logs or keys; the notice passes axe WCAG 2.2 AA in light and dark at every width. | `GeneralRateLimitFallbackTests.cs`; e2e `visual/general-rate-limit-screens.spec.ts` |

## Threats and mitigations

| Threat | Mitigation | Tests |
|---|---|---|
| Spoofed forwarded headers | Only the Caddy hop is trusted (`ForwardLimit` 1, known networks outside Development); IPv6 grouped by /64 | `GeneralRateLimitTests.cs`; `ClientAddressPartitionTests.cs` |
| Exhausting someone else's quota | Account quota spent only by that account; organization quota counted only after the membership check | `GeneralOrganizationRateLimitTests.cs` |
| Scanning without a session | 120/min per address on top of the sign-in and recovery policies | `GeneralRateLimitTests.cs` |
| Valkey outage switching protection off | In-memory fallback for general limits; 503 for security policies; 5 s breaker on timeouts | `GeneralRateLimitFallbackTests.cs` |
| Personal data in limit telemetry | Hashed address and ids in keys; no address in logs | `GeneralRateLimitFallbackTests.cs` |
| Connection exhaustion | Explicit `max_connections`, smaller pools, worst-case test | `ConnectionBudgetTests.cs` |

Residual: distributed attacks from many addresses need edge protection (documented in `docs/deploy.md`). Many
people behind one address share the anonymous 120/min. A database failure in the organization lookup answers 500,
because that request needs the database anyway.

## Modules

- **Api**: `Infrastructure/RateLimiting/{GeneralRateLimitMiddleware, LocalGeneralRateLimiter, ClientAddressPartition,
  GeneralRateLimitOptions, ValkeyRateLimiter}`, `GeneralRateLimitResponseTransformer`, the `SignInOptions` policy.
- **Core**: `InstallationSecretKey.TryGetAsync`, `ClientAddressHasher.TryHashAsync`, organization pool 3.
- **AppHost**: `PostgresConnectionLimit.MaxConnections` (800) passed to PostgreSQL.
- **Web**: `core/http/{general-rate-limit, general-rate-limit-interceptor, default-retry-seconds}`,
  `shared/general-rate-limit-notice`, the shell frame and the account panel.

## Data changes

None. Configuration: `RateLimiting:General:*` and `RateLimiting:SignInOptions:*`; PostgreSQL starts with
`max_connections=800`.

## Decisions during execution and review

- ADR 0028 records the middleware layer, its order, the in-memory fallback and the breaker.
- `max_connections` is 800, not the 300 first mentioned: the worst case computed from the code is 788.
- The notice uses `aria-live="polite"` on a permanent host instead of `role="status"`, so it is announced reliably
  without colliding with pages that query the first status region.
- ADR 0027 still states an organization pool of 5; ADRs are not edited, so this record, the README and
  `docs/deploy.md` carry the new value of 3.
