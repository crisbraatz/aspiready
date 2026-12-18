# Rate limits

Aspiready protects the API with two complementary rate-limiting layers backed by Valkey atomic counters (ADR 0028): a pipeline-wide general API limiter with automatic in-memory fallback, and 24 per-operation endpoint policies that fail closed when Valkey is unavailable.

## General API rate-limit middleware

`GeneralRateLimitMiddleware` (`app.UseGeneralRateLimits()`) runs after `UseAuthentication()` and before `UseAuthorization()`, covering every `/api` path (including unmatched paths and requests that later return `401`/`403`) except endpoints marked `[DisableRateLimiting]` (`/api/openapi/{documentName}.json`, `/api/docs`) and short-circuited health probes (`/health/live`, `/health/ready`).

All four layers share one configurable window (`RateLimiting:General:Window`, default `00:01:00`, validated `>= 1s`):

| Layer (`GeneralRateLimitLayer`) | Config key (`RateLimiting:General:*`) | Default | Scope |
| --- | --- | ---: | --- |
| `AnonymousPerClientAddress` | `AnonymousPerClientAddress` | `120` | Unauthenticated requests, per trusted client IP |
| `ClientAddressCeiling` | `ClientAddressCeiling` | `2400` | All `/api` requests (anonymous or signed in), per trusted client IP |
| `Account` | `Account` | `600` | Signed-in requests, per account ID |
| `Organization` | `Organization` | `6000` | `/api/organizations/{id}/...` requests, checked only after IP/account pass and only for active members of an active organization |

Client IP partitioning (`ClientAddressPartition.Of`) unwraps IPv4-mapped IPv6 addresses to IPv4 and groups IPv6 addresses by `/64` prefix. `ForwardedHeadersExtensions` sets `ForwardLimit = 1` and requires explicit `ForwardedHeaders:KnownNetworks` outside Development (`172.30.0.0/24` in Compose) so untrusted clients cannot spoof `X-Forwarded-For`.

## Layered per-operation policies

After the general middleware allows a request, sensitive endpoints enforce dedicated limits via `RateLimitEndpointFilter` (`.RequireRateLimit(policy, partitions)`) or inline delivery limiters (`RecoveryDeliveryLimit`, `EmailChangeDeliveryLimit`). Defaults are validated at startup in `RateLimitingHostingExtensions`:

- **Authentication, invitations, and grants**: `TokenExchange` (10 / 15m, IP), `Invitations` (30 / 15m, IP), `SignIn` (30 / 15m, IP), `SignInOptions` (120 / 15m, IP), `TotpVerification` (10 / 15m, IP + account via session or sign-in challenge cookie, or IP during recovery), `Grants` (20 / 15m, IP + account).
- **Recovery and email change**: `RecoveryRequests` (10 / 15m, IP), `RecoveryEmail` (3 / 1h, hashed email — silently withholds email while returning `202`), `RecoveryVerification` (10 / 15m, IP), `RecoverySession` (30 / 15m, IP), `EmailChangeRequests` (5 / 1h, account), `EmailChangeEmail` (3 / 1h, hashed email — silently withholds email), `EmailChangeVerification` (10 / 15m, account).
- **Organizations, members, profile, and platform**: `OrganizationCreation` (10 / 1h, account), `OrganizationInvitations` (10 / 15m, account), `OrganizationInvitationSending` (50 / 1h, active org admins only, stacked with `OrganizationInvitations`), `LogoUploads` (20 / 15m, account), `OrganizationChanges` (20 / 15m, account), `MembershipChanges` (30 / 15m, account), `PlatformChanges` (30 / 15m, account), `ProfileChanges` (30 / 15m, account), `PhotoUploads` (20 / 15m, account), `AccountDeletion` (5 / 15m, account), `NoteChanges` (60 / 15m, account).

## Valkey atomic counters and automatic local fallback

`ValkeyRateLimiter` runs a single atomic Lua script (`INCR`, `EXPIRE ... NX`, `TTL`) with `RateLimiting:CommandTimeout` (default `500ms`, `AbortOnConnectFail = false`). Keys follow `ratelimit:{policy}:{partition}:{hash}` using HMAC-SHA256 for client IPs (`ClientAddressHasher`) and emails, or SHA-256 for account/organization IDs — no raw IPs or PII enter Valkey.

- **General layers fall back automatically**: When `!valkey.IsConnected`, on a `RedisException`/`TimeoutException` (tripping a 5-second retry delay so requests do not stall), or before bootstrap has created the installation secret, `GeneralRateLimitMiddleware` switches transparently to `LocalGeneralRateLimiter` (per-instance `System.Threading.RateLimiting.PartitionedRateLimiter` fixed windows with the same limits). Outage entry and recovery are each logged once without client addresses.
- **Specific policies fail closed**: `RateLimitEndpointFilter`, `RecoveryDeliveryLimit`, and `EmailChangeDeliveryLimit` never fall back to local memory; on Valkey failure they return `503 Service Unavailable` (`code: "rateLimit.unavailable"`).
- **Readiness**: `ValkeyReadinessCheck` pings Valkey with a 2-second timeout and reports `Degraded` (HTTP `200`) during an outage so the API keeps serving normal traffic on local general limits.

## `429` / `Retry-After` handling and Angular notices

- **API responses**: Rejections set `Retry-After` (seconds, minimum 1) and return `429 Too Many Requests` (`application/problem+json`) with `code: "rateLimit.general"` from general middleware or `code: "rateLimit.exceeded"` from specific policies. `GeneralRateLimitResponseTransformer` documents `429` and `Retry-After` on every OpenAPI operation without `[DisableRateLimiting]`.
- **Angular UI**: `generalRateLimitInterceptor` catches `429 rateLimit.general` without retrying, reads `Retry-After` (defaulting to 60s), and updates `GeneralRateLimit`. `GeneralRateLimitNotice` (`aria-live="polite"`) renders a global countdown banner inside the shell and account panel. When a form handles a specific `429 rateLimit.exceeded` error via `RateLimitNotice` (`role="alert"`), it calls `generalRateLimit.claim()` so duplicate banners never appear.

## Connection sizing (`max_connections=800`)

AppHost passes `-c max_connections=800` (`PostgresConnectionLimit.MaxConnections`, ADR 0028) to PostgreSQL in both local development and published Compose. Pool sizes per process are bounded to `20` (platform), `2` (tenant registry), `3` (maintenance `postgres` DB), and `3` per organization (`OrganizationConnectionFactory.MaxPoolSize`). For 100 organizations with 1 API, 1 Worker, and an overlapping `bootstrap` run, the worst-case budget is `788 <= 800`, enforced by `ConnectionBudgetTests`. See [Rate limiting](../deploy.md#rate-limiting) and [Database connections](../deploy.md#database-connections) in the deploy guide.

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Api/Infrastructure/RateLimiting/GeneralRateLimitMiddleware.cs` | 4-layer general `/api` middleware, 5-s breaker, local fallback |
| `src/Aspiready.Api/Infrastructure/RateLimiting/GeneralRateLimitOptions.cs` | `RateLimiting:General` defaults and startup validation |
| `src/Aspiready.Api/Infrastructure/RateLimiting/ValkeyRateLimiter.cs` | Atomic Valkey Lua counter and hashed key layout |
| `src/Aspiready.Api/Infrastructure/RateLimiting/LocalGeneralRateLimiter.cs` | Per-instance `System.Threading.RateLimiting` fallback |
| `src/Aspiready.Api/Infrastructure/RateLimiting/RateLimitingOptions.cs` | All 24 per-operation policies and `CommandTimeout` |
| `src/Aspiready.Api/Infrastructure/RateLimiting/RateLimitEndpointFilter.cs` | Endpoint filter returning `429 rateLimit.exceeded` or `503 rateLimit.unavailable` |
| `src/Aspiready.Api/Infrastructure/RateLimiting/ClientAddressPartition.cs` | IPv4 normalization and IPv6 `/64` prefix grouping |
| `src/Aspiready.Api/Infrastructure/ForwardedHeadersExtensions.cs` | Trusted proxy `KnownNetworks` and `ForwardLimit = 1` |
| `src/Aspiready.AppHost/PostgresConnectionLimit.cs` | `MaxConnections = 800` PostgreSQL limit |
| `src/web/src/app/core/http/general-rate-limit-interceptor.ts` | Intercepts `429 rateLimit.general` and reads `Retry-After` |
| `src/web/src/app/shared/general-rate-limit-notice/general-rate-limit-notice.ts` | Global polite countdown banner with suppression coordination |
| `src/web/src/app/shared/rate-limit-notice/rate-limit-notice.ts` | Page-level alert banner for specific policy limits |
