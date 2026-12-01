# Cookies, expiration, SecurityStamp and device sessions

Markers: **[docs]** stated in pages read; **[compose]** project composition; **[verify]** unconfirmed.

Sources:
- https://learn.microsoft.com/aspnet/core/security/authentication/cookie?view=aspnetcore-10.0
- https://learn.microsoft.com/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0
- https://learn.microsoft.com/aspnet/core/security/authentication/identity-api-authorization?view=aspnetcore-10.0 (sign out everywhere, security stamp)
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.authentication.cookies.iticketstore?view=aspnetcore-10.0
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.authentication.cookies.cookieauthenticationoptions.sessionstore?view=aspnetcore-10.0
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.signinmanager-1?view=aspnetcore-10.0
- https://learn.microsoft.com/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0 (SameSite notes)

## Cookie configuration [docs, with project values]

`ConfigureApplicationCookie` must run after `AddIdentityCore` / `AddIdentity` / `AddDefaultIdentity`. Documented options: `Cookie.Name`, `Cookie.HttpOnly`, `ExpireTimeSpan`, `SlidingExpiration`, `LoginPath`, `AccessDeniedPath`, `ReturnUrlParameter`.

```csharp
services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "__Host-aspiready";          // __Host- prefix: browser rule (Secure, Path=/, no Domain) [not MS docs]
    options.Cookie.HttpOnly = true;                    // [docs]
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;     // same-origin SPA behind Caddy
    options.ExpireTimeSpan = sessionOptions.IdleTimeout;   // per environment, from configuration
    options.SlidingExpiration = true;                  // [docs]
    options.SessionStore = ticketStore;                // device sessions, see below
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});
```

- Authentication cookies are "essential" by default (`IsEssential = true`), allowed without consent. [docs]
- [docs] Starting with ASP.NET Core 10, "known API endpoints no longer redirect to login pages when using cookie authentication; they return 401/403". Which endpoints count as known (for example Minimal API handlers returning JSON) is explained in the "API endpoint authentication behavior" page, not read [verify]. Keep the explicit 401/403 delegates above for safety; assigning individual delegates does not replace the Identity validators.
- SameSite [docs]: `Strict` = first-party contexts only; `Lax` (browser/ASP.NET Core default) = also top-level GET navigations; `None` requires `Secure`. SameSite is defense in depth, combine with antiforgery. With `Strict`, the first document request arriving from an e-mail link carries no cookie; the SPA shell is public and the following same-origin XHR calls carry it, so this works for a SPA.
- `CookiePolicyOptions.MinimumSameSitePolicy` can raise the cookie's SameSite: matrix in the cookie article. [docs]
- Sign-in over HTTPS only; Caddy terminates TLS, so make Kestrel see HTTPS via forwarded headers (`X-Forwarded-Proto`) or the `Secure` policy `Always` still sets the flag but redirects and `Request.IsHttps` checks need correct forwarded headers [verify: forwarded headers page not read].

### Expiration per environment [compose]

| Environment | Idle timeout (`ExpireTimeSpan`, sliding) | Absolute cap | Persistent |
|---|---|---|---|
| Development | 8 h | none | no |
| Test / staging | 8 h | 24 h | no |
| Production | 30 min to 2 h (decide with the product owner) | 12 h to 7 days | no (`IsPersistent=false`); optional "stay signed in" with explicit user consent |

Bind to configuration: `SessionOptions { TimeSpan IdleTimeout; TimeSpan AbsoluteLifetime; }` validated at startup.

- [docs] `AuthenticationProperties.IsPersistent` controls session vs persistent cookie. Persistence should only be enabled with explicit user consent ("remember me").
- [docs] `ExpiresUtc` sets an absolute expiry and overrides `ExpireTimeSpan`; the doc's example says it "ignores any sliding expiration settings". To have idle timeout AND an absolute cap, store the issue time in the ticket (`IssuedUtc` or a claim) and reject in the ticket store or `ValidatePrincipal` once `now - IssuedUtc > AbsoluteLifetime`. [compose]
- Use `TimeProvider` in your own checks. Whether the cookie handler itself uses an injectable clock in options [verify] — for tests of cookie expiry prefer testing your ticket-store logic with `FakeTimeProvider`.
- Sliding expiry renews only after half of the window has elapsed [known Identity behavior, not in pages read; verify]. Do not assert exact renewal instants in tests.

## SecurityStamp [docs]

- The default Identity setup registers a `SecurityStampValidator` on the application cookie and on the two-factor cookie. It runs in `OnValidatePrincipal` at a regular interval and compares the stamp claim to the stored stamp.
- `userManager.UpdateSecurityStampAsync(user)` invalidates all existing cookies "the next time they are checked". This is the documented "sign out everywhere".
- Interval trade-off: shorter = faster revocation, more database reads. Set with `Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = ...)`. The docs example uses 1 minute. The default value is not stated in the pages read [verify].
- `SignInManager.ValidateSecurityStampAsync(ClaimsPrincipal)` and `ValidateTwoFactorSecurityStampAsync(ClaimsPrincipal)` exist for manual use.
- `RefreshSignInAsync(user)` "refreshes the sign-in ... preserving existing AuthenticationProperties". After `UpdateSecurityStampAsync` for the current user, call it so the current session carries the new stamp and survives. [docs for the method; sequence is compose]

Call `UpdateSecurityStampAsync` after: passkey added or removed, TOTP enabled/disabled/reset, recovery key rotated, recovery completed, e-mail changed, "sign out all other devices". Keep the current session via `RefreshSignInAsync` when the action is initiated by a signed-in user (not after recovery: there the session ends).

Revocation latency = `ValidationInterval` (stamp only) or immediate (ticket store removal, below). For sensitive roles use both.

## Back-end changes [docs]

"Once a cookie is created, the cookie is the single source of identity." To react to a disabled or deleted user, the `ValidatePrincipal` event (or the ticket store) must check. Validating on every request has a performance cost, so cache (Valkey or `IMemoryCache`, a few seconds) rather than hitting PostgreSQL each time. Identity's own validator already uses `ValidationInterval`.

Caution [verify]: assigning `options.Events.OnValidatePrincipal` or `options.EventsType` replaces or wraps the handler registered by Identity's `SecurityStampValidator`. If you must hook it, call the existing delegate first. Prefer the `ITicketStore` approach below, which needs no event.

## Listing and ending device sessions [compose on documented ITicketStore]

Identity has no built-in session store or list. [docs: nothing in the pages read describes one.]

Documented building blocks:
- `CookieAuthenticationOptions.SessionStore` of type `ITicketStore`: "an optional container in which to store the identity across requests. When used, only a session identifier is sent to the client." [docs]
- `ITicketStore` methods [docs, each with overloads taking `HttpContext` and/or `CancellationToken`]: `StoreAsync(AuthenticationTicket)` returns the key; `RenewAsync(key, ticket)`; `RetrieveAsync(key)` returns the ticket or `null`; `RemoveAsync(key)`.

Design:

```csharp
public sealed class DbTicketStore(
    IDbContextFactory<AppDbContext> dbFactory,
    TicketSerializer serializer,       // Microsoft.AspNetCore.Authentication.TicketSerializer.Default [verify]
    TimeProvider timeProvider) : ITicketStore
{
    public async Task<string> StoreAsync(
        AuthenticationTicket ticket, HttpContext httpContext, CancellationToken cancellationToken)
    {
        string key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));   // opaque, 256 bit
        await using AppDbContext db = await dbFactory.CreateDbContextAsync(cancellationToken);
        db.UserSessions.Add(new UserSession
        {
            Key = key,
            UserId = ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier)!,
            Ticket = serializer.Serialize(ticket),
            CreatedAt = timeProvider.GetUtcNow(),
            LastSeenAt = timeProvider.GetUtcNow(),
            ExpiresAt = ticket.Properties.ExpiresUtc,
            UserAgent = Truncate(httpContext.Request.Headers.UserAgent.ToString(), 256),
            IpHash = HashIp(httpContext.Connection.RemoteIpAddress)
        });
        await db.SaveChangesAsync(cancellationToken);
        return key;
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket, HttpContext httpContext, CancellationToken cancellationToken) { /* update Ticket, ExpiresAt, LastSeenAt */ }
    public Task<AuthenticationTicket?> RetrieveAsync(string key, HttpContext httpContext, CancellationToken cancellationToken) { /* null if row missing/revoked/expired */ }
    public Task RemoveAsync(string key, HttpContext httpContext, CancellationToken cancellationToken) { /* delete row */ }
    // The overloads without HttpContext delegate to the ones above with a null-safe path.
}
```

- Table `user_sessions(key PK, user_id idx, ticket bytea, created_at, last_seen_at, expires_at, user_agent, ip_hash)`.
- Listing for the account page: `SELECT ... WHERE user_id = @id AND expires_at > now` and mark the current one by comparing keys (expose the current key id only to the server; return an opaque `sessionId` = HMAC or separate GUID column to the client, never the cookie key).
- Ending one session: delete the row. The next request from that browser finds no ticket and is unauthenticated, immediately, regardless of `SecurityStamp` interval. Ending all others: delete rows where `user_id = @id AND key <> @current`, optionally also `UpdateSecurityStampAsync` + `RefreshSignInAsync`.
- `RetrieveAsync` runs on every request. Cache hits in a short in-memory or Valkey cache (a few seconds) and invalidate on removal. Update `LastSeenAt` at most once a minute. [compose]
- A cleanup job removes expired rows.
- Cookie size stays tiny, as a side benefit [docs: "mitigate issues with serializing large identities"].
- Absolute lifetime: check `CreatedAt + AbsoluteLifetime` in `RetrieveAsync`. [compose]
- The ticket still holds the security-stamp claim, so Identity's stamp validation keeps working on top of the store. [compose; the validator reads the principal; verify in an integration test that revocation by stamp still works with a store]
- [verify] The serializer type and the exact `TicketSerializer` API for storing tickets (`TicketSerializer.Default.Serialize/Deserialize`) were not read; the ASP.NET Core docs for ITicketStore only describe the interface. If unsure, store claims and properties in your own columns and rebuild the `AuthenticationTicket`.
- [verify] How `ITicketStore` interacts with the two-factor cookies. This project does not use the Identity two-factor cookies.

Alternative without a ticket store [compose]: a `session_id` claim written at sign-in plus a check in `ValidatePrincipal` against Valkey. Needs the event hook (see the caution above), is hit on every request, and keeps the whole identity in the cookie. Prefer the ticket store.

Restricted recovery sessions: store with `session_kind=recovery`, shorter absolute lifetime, excluded from the "devices" list or labeled.

## Logout [docs]

`SignInManager.SignOutAsync()` clears the cookie. It does not invalidate bearer tokens (not used here). With a ticket store, `RemoveAsync` also runs when the handler signs out, deleting the row [verify in a test].

## Uncertainties

- [verify] Defaults of `SecurityStampValidatorOptions.ValidationInterval` and cookie renewal rule.
- [verify] `TicketSerializer` usage and `AddIdentityCookies` registration; see `SKILL.md`.
- [verify] Interaction of a custom `SessionStore` with `SecurityStampValidator.ValidatePrincipalAsync` replacing the principal (`ShouldRenew` triggers `RenewAsync`).
