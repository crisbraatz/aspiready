# 28. General API rate limits as a pipeline middleware with a local fallback

Status: Accepted · 2026-12-16

## Context

ADR 0008 keeps rate-limit counters atomic in Valkey and rejected in-memory counters. The 23 specific policies are
opt-in endpoint filters per route group (`RequireRateLimit`), so a route group that forgets the filter stays
unlimited, unmatched `/api` paths are never counted, and nothing bounds the total traffic of one address, one
account or one organization. The product now has a volume target and needs general limits over all `/api` traffic,
without editing every endpoint. These facts shaped the decision:

- The organization layer must count only requests from authorized members, so an outsider cannot spend an
  organization's budget. Membership is resolved in the platform database, which needs an asynchronous lookup.
- Valkey outages must not turn every request into an error, but the specific security policies (sign-in, TOTP,
  invitations) must keep failing closed with `503`.
- Before `bootstrap` creates the installation secret, the client address cannot be HMAC-hashed for Valkey keys.
- Limit logs and counter keys must carry no personal data.

## Decision

- **One pipeline middleware.** `GeneralRateLimitMiddleware` runs after `UseAuthentication()` and before
  `UseAuthorization()`, so it knows whether the caller is signed in, still counts requests that later answer 401 or
  403, and runs before the specific endpoint filters. Whichever limit trips first answers: `429 rateLimit.general`
  for the general layers, `429 rateLimit.exceeded` for a specific policy. Every future endpoint inherits the layer;
  an endpoint opts out with the framework's `DisableRateLimiting()` metadata (OpenAPI and Scalar endpoints). Health
  checks are short-circuited and never reach it.
- **Layers.** Anonymous per trusted client address (120 per minute), a ceiling per client address (2400), per
  account (600) and per organization (6000), over one shared window (`RateLimiting:General`, validated on start).
  IPv6 addresses are grouped by `/64` and IPv4-mapped addresses count as IPv4.
- **Organization layer after authorization.** The middleware calls `OrganizationAccess.ResolveForMembersAsync`, the
  same rule `OrganizationWorkspace` uses (ADR 0027), and only after the address and account layers allowed the
  request. Outsiders, platform administrators without membership, blocked or removed members and suspended
  organizations are never counted.
- **Counters stay in Valkey.** `ValkeyRateLimiter` takes explicit policy options and reuses the same atomic script
  and key layout (`ratelimit:{policy}:{partition}:{hash}`).
- **Local fallback for the general layers only.** When Valkey is disconnected, or a command fails with a Valkey or
  timeout error, the general layers use `LocalGeneralRateLimiter`, a fixed-window partitioned limiter from
  `System.Threading.RateLimiting` (part of the ASP.NET Core shared framework, no new package) with the same limits
  and window, per instance. A disconnected multiplexer skips Valkey at once, so requests do not wait for the command
  timeout. One warning is logged when the fallback starts and one information message when Valkey answers again,
  without client addresses. This nuances ADR 0008 without superseding it: Valkey remains the source of truth, and
  in-memory counters are a degraded mode that multiplies the effective limit by the number of replicas.
- **Specific policies are unchanged.** They still answer `503 rateLimit.unavailable` when Valkey is down, and
  readiness stays `Degraded` with HTTP 200.
- **Missing installation secret.** The address layers use `ClientAddressHasher.TryHashAsync`. When the secret does
  not exist yet, they use the in-memory counters for that request, with the address only in process memory, instead
  of an unkeyed hash in Valkey or an exception.
- **Contract.** `GeneralRateLimitResponseTransformer` adds a `429` response (`rateLimit.general`, `Retry-After`) to
  every `/api` operation in the OpenAPI document, so the contract stays honest without editing every endpoint. The
  sign-in options request, which the page makes on every load, has its own `SignInOptions` policy so it does not
  spend the `SignIn` attempts.
- **Edge protection.** The limits are a per-instance safety net. Distributed attacks need edge protection (CDN or WAF
  rules, provider DDoS protection or Caddy at the edge), documented in `docs/deploy.md`.

## Alternatives

- A filter on every route group: rejected, a missed group stays unlimited and unmatched paths are not counted.
- The built-in `UseRateLimiter`: rejected. Its partition factory is synchronous (the organization layer needs an
  asynchronous membership lookup), it has no Valkey store and it adds a second 429 pipeline.
- Counting the organization after the response, or checking membership with a read-before: rejected. Invalid payloads
  from an outsider would spend the organization's budget, and a read-before would answer 429 instead of 404.
- A membership cache for the organization layer: rejected; ADR 0025 rejects caching access decisions and Wolverine
  scopes cannot share a per-request cache.
- Failing open when Valkey is down: rejected, the service would be unprotected exactly when it is degraded.
- Answering 503 for the general layers when Valkey is down: rejected, it turns a cache outage into a full outage.
- Skipping the anonymous layer without the installation secret: rejected, the API would be unlimited before
  bootstrap finishes.

## Consequences

- Each organization request costs two small indexed platform queries for the membership check, after the cheaper
  layers passed.
- During a Valkey outage the general limits are per instance, so they are weaker with several replicas; the specific
  security policies keep failing closed.
- A new `/api` endpoint is limited by default; an endpoint that must not be counted needs `DisableRateLimiting()`.
- The `SignIn` policy no longer counts the options request, and `SignInOptions` (120 per 15 minutes per client
  address) is a 24th specific policy.
- Behind shared addresses (offices, mobile networks) the anonymous limit can be reached by many people; the limits
  are configuration, documented in `docs/deploy.md`.
- After a Valkey timeout or error the middleware stays on the local counters for five seconds before asking Valkey
  again, so up to three layers per request do not each wait for the command timeout.
- A database failure in the organization-layer membership lookup answers 500: that request needs the database anyway.
