# 25. Keep device sessions server side in the platform database

Status: Accepted · 2026-12-02

## Context
ADR 0013 says sessions use Secure, HttpOnly cookies with antiforgery. The sign-in feature adds a list of
device sessions in Security, ending one session or all others, and requires that ending a session or
blocking an account takes effect on the next request. The user chose per-request validation against the
database with no cache, an idle timeout of 8 hours and an absolute lifetime of 24 hours, configurable per
environment, and SameSite=Strict for the session cookie. The Identity application cookie keeps the whole
identity in a Data Protection ticket and revokes it only through the security stamp check, which runs at an
interval. This ADR refines the session part of ADR 0013; the rest of ADR 0013 stands and it is not superseded.

## Decision
- Each session is a `DeviceSessions` row in the platform database: account, SHA-256 hash of the token,
  browser and operating system names derived from the User-Agent, `CreatedAt` and `LastUsedAt`. No raw
  User-Agent and no IP address is stored. The client sees only the public session id (a UUID v7), never the
  token.
- The cookie `__Host-aspiready-session` carries a random 256-bit token (base64url), Secure, HttpOnly,
  SameSite=Strict, with Max-Age equal to the absolute lifetime. The SPA only makes same-origin requests, so
  Strict costs nothing: a cross-site navigation loads only the public app shell, and its following calls carry
  the cookie. Every sign-in creates a new session and ends the one the request carried.
- A custom `SessionAuthenticationHandler` is the default scheme. On every request it hashes the cookie value
  and runs one indexed query joining `DeviceSessions` and `AspNetUsers`. It fails when the row is missing,
  idle-expired, absolute-expired or the account is not `Active`, and answers 401 or 403 with ProblemDetails.
  There is no cache.
- The Identity application cookie and its `SecurityStampValidator` are no longer used for sessions;
  revocation is deleting the row. Only the Identity two-factor user id cookie stays, because Identity keeps
  the passkey ceremony state there, and `SignInManager` is kept for passkey options and assertions only.
- `SessionOptions` (`Sessions:IdleTimeout` 8 h, `Sessions:AbsoluteLifetime` 24 h) are bound in Core,
  validated on start and shared by the Api and the Worker.
- `LastUsedAt` is written at most once every 5 minutes, with a single `ExecuteUpdateAsync`. Idle time is
  measured from the stored value, so a session may idle out up to 5 minutes early.
- The Worker purges idle- and absolute-expired sessions every 15 minutes (`Maintenance:PurgeInterval`)
  together with the other expired authentication state; the purge is idempotent and safe with several
  replicas.

## Alternatives
- `CookieAuthenticationOptions.SessionStore` with an `ITicketStore` over the database: rejected. The cookie
  would still hold a Data Protection protected key, renewal would follow the cookie handler's sliding rule,
  the absolute lifetime would need its own hook, and tickets would need serialization alongside the security
  stamp validator. The custom handler is smaller and matches the decision exactly.
- Identity application cookie with a session id claim checked in `ValidatePrincipal`: rejected because it
  wraps Identity's validator event and keeps the whole identity in the cookie.
- Caching the session lookup in Valkey or memory: rejected by the user; revocation must not wait for a cache
  entry to expire.
- SameSite=Lax: rejected; nothing in the product needs the cookie on cross-site navigation.

## Consequences
- Every authenticated request costs one indexed query on the platform database, plus at most one update
  every 5 minutes per session.
- Ended sessions and blocked accounts fail on the next request by construction, without waiting for a
  security stamp interval; changing the security stamp no longer signs anyone out.
- Leaking a database dump exposes only token hashes, not usable cookies; the Data Protection key ring no
  longer protects the session cookie (ADR 0022 still covers the antiforgery, invitation and challenge cookies).
- Idle expiry is precise to 5 minutes, not to the second.
- Expired rows are removed by the Worker; until then the handler already rejects them.
