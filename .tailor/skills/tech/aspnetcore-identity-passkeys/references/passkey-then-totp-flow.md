# Passkey, then TOTP, then session

Markers: **[docs]** stated in pages read; **[compose]** composition by this project; **[verify]** unconfirmed.

Sources:
- https://learn.microsoft.com/aspnet/core/security/authentication/passkeys/?view=aspnetcore-10.0 (assertion, `PerformPasskeyAssertionAsync`, state protection pattern)
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.signinmanager-1?view=aspnetcore-10.0
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.signinmanager-1.signinortwofactorasync?view=aspnetcore-10.0
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.identityconstants?view=aspnetcore-10.0
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.usermanager-1?view=aspnetcore-10.0
- https://learn.microsoft.com/aspnet/core/security/authentication/mfa?view=aspnetcore-10.0
- https://learn.microsoft.com/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0

## What the docs confirm and what they do not

Confirmed [docs]:
1. `PerformPasskeyAssertionAsync(credentialJson)` validates the assertion and returns user and updated passkey "without immediately signing in the user".
2. `PasskeySignInAsync` = assertion + sign in (application cookie). Passkeys are "a primary authentication factor, not a second factor". No built-in 2FA.
3. `UserManager.VerifyTwoFactorTokenAsync(user, tokenProvider, token)` verifies a TOTP; `IdentityOptions.Tokens.AuthenticatorTokenProvider` names the provider used for authenticator sign-ins.
4. `SignInManager.SignInAsync(user, AuthenticationProperties, string? authenticationMethod)`, `SignInAsync(user, bool, string?)`, `SignInWithClaimsAsync(user, ..., IEnumerable<Claim>)` issue the application cookie.
5. `SignInManager.SignInOrTwoFactorAsync(user, isPersistent, loginProvider, bypassTwoFactor)`: "Signs in the user if bypassTwoFactor is false; otherwise stores the user for use after a two factor check". Declared `protected virtual`.
6. `SignInManager.GetTwoFactorAuthenticationUserAsync()`, `TwoFactorAuthenticatorSignInAsync(code, isPersistent, rememberClient)`, `TwoFactorRecoveryCodeSignInAsync(code)` are public. `IdentityConstants.TwoFactorUserIdScheme` is "the scheme used to identify Two Factor authentication cookies for round tripping user identities".
7. The default `SecurityStampValidator` is registered on the application cookie and on the two-factor cookie.
8. The passkeys article shows the pattern for holding short-lived state in a Data Protection protected cookie: `HttpOnly`, `Secure`, `SameSite=Strict`, `MaxAge` 5 minutes, delete before use, reject on `CryptographicException`. It is shown for attestation state, not for MFA.
9. The mfa article shows adding an `amr` claim (`mfa` / `pwd`) through `IUserClaimsPrincipalFactory<TUser>` and requiring it with an authorization policy.

Not documented (this project composes it):
- Any official sequence "passkey assertion, then TOTP, then application cookie".
- Whether `TwoFactorAuthenticatorSignInAsync` can follow a passkey assertion (it expects the user stored by `SignInOrTwoFactorAsync` in the two-factor user-id cookie). Only reachable by subclassing `SignInManager<T>` [verify].

## Recommended composition: own pending-MFA ticket (no SignInManager subclass)

Principle: the application cookie is issued only once, after both factors passed. Between the factors the browser holds an opaque pending ticket that proves "passkey assertion done for user X at time T" and has no authorization value.

```
POST /api/auth/passkey/options     -> MakePasskeyRequestOptionsAsync(null)         (anonymous, rate limited)
POST /api/auth/passkey/assert      -> PerformPasskeyAssertionAsync                 (anonymous, rate limited)
      no TOTP:   SignInAsync -> application cookie, 204
      TOTP on:   create pending ticket, 200 { requiresTotp: true }
POST /api/auth/totp/verify         -> consume pending ticket, VerifyTwoFactorTokenAsync
      success:   SignInAsync -> application cookie, 204
```

### Pending ticket [compose]

- Server-side record in Valkey: key `auth:pending:{ticketId}`, value `{userId, passkeyCredentialId, issuedAt, ip hash, attempts}`, TTL 5 minutes.
- `ticketId` is 256-bit random (`RandomNumberGenerator.GetBytes(32)`), base64url, delivered in a cookie `__Host-pending-mfa`: `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/`, `MaxAge` 5 minutes. No user id in the cookie. (The Data Protection protected cookie from the docs pattern is an alternative; a server-side record additionally gives single use and attempt counting.)
- Verify attempts: max 5 per ticket, then delete the ticket. Every failure also calls `AccessFailedAsync(user)`; check `IsLockedOutAsync(user)` first.
- Consume atomically: Valkey `GETDEL` on success path or Lua check-and-delete so two parallel requests cannot both succeed. Delete the ticket before issuing the cookie.

### Assert endpoint

```csharp
public sealed class PasskeyLoginService(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IPendingTicketStore tickets,
    TimeProvider timeProvider)
{
    public async Task<LoginStep> AssertAsync(
        string credentialJson,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        PasskeyAssertionResult<ApplicationUser> assertion =
            await signInManager.PerformPasskeyAssertionAsync(credentialJson);

        if (!assertion.Succeeded || assertion.User is null)
        {
            return LoginStep.Rejected;
        }

        ApplicationUser user = assertion.User;

        if (!user.EmailConfirmed || await userManager.IsLockedOutAsync(user))
        {
            return LoginStep.Rejected;       // same response shape as any failure
        }

        // Required by the docs: persist sign count and flags.
        await userManager.AddOrUpdatePasskeyAsync(user, assertion.Passkey!);

        if (!await userManager.GetTwoFactorEnabledAsync(user))
        {
            await IssueSessionAsync(user, http, passkeyOnly: true);
            return LoginStep.SignedIn;
        }

        string ticketId = await tickets.CreateAsync(
            user.Id, TimeSpan.FromMinutes(5), timeProvider.GetUtcNow(), cancellationToken);
        PendingCookie.Append(http, ticketId, TimeSpan.FromMinutes(5));
        return LoginStep.TotpRequired;
    }
}
```

### TOTP verify endpoint

```csharp
public async Task<LoginStep> VerifyTotpAsync(string code, HttpContext http, CancellationToken ct)
{
    string? ticketId = PendingCookie.Read(http);
    PendingTicket? ticket = ticketId is null ? null : await tickets.PeekAsync(ticketId, ct);
    if (ticket is null)
    {
        return LoginStep.Rejected;
    }

    ApplicationUser? user = await userManager.FindByIdAsync(ticket.UserId);
    if (user is null || await userManager.IsLockedOutAsync(user))
    {
        await tickets.DeleteAsync(ticketId!, ct);
        return LoginStep.Rejected;
    }

    string normalized = code.Replace(" ", string.Empty).Replace("-", string.Empty);

    bool valid = await userManager.VerifyTwoFactorTokenAsync(
        user,
        userManager.Options.Tokens.AuthenticatorTokenProvider,
        normalized);

    if (!valid || !await totpReplayGuard.TryAcceptAsync(user.Id, normalized, ct))
    {
        await userManager.AccessFailedAsync(user);
        await tickets.RegisterFailureAsync(ticketId!, maxAttempts: 5, ct);
        return LoginStep.Rejected;
    }

    await userManager.ResetAccessFailedCountAsync(user);
    await tickets.DeleteAsync(ticketId!, ct);          // single use
    PendingCookie.Delete(http);
    await IssueSessionAsync(user, http, passkeyOnly: false);
    return LoginStep.SignedIn;
}
```

- `userManager.Options.Tokens.AuthenticatorTokenProvider` is documented (`UserManager.Options`, `TokenOptions.AuthenticatorTokenProvider`). `TokenOptions.DefaultAuthenticatorProvider` is the constant normally used [verify, not fetched].
- Replay guard [compose]: the QR-code article warns "the user can enter the code multiple times and authenticate successfully before it expires". Identity does not track used codes. `TryAcceptAsync` does `SET auth:totp-used:{userId}:{code} 1 NX EX 90` in Valkey and returns false if it already existed.
- Strip spaces and hyphens from user input before verifying [the Identity UI template does this; not fetched].
- Server time must be accurate (TOTP window 30 s) [docs]. Use NTP.

### Issuing the session

```csharp
private async Task IssueSessionAsync(ApplicationUser user, HttpContext http, bool passkeyOnly)
{
    AuthenticationProperties properties = new()
    {
        IsPersistent = false,                       // session cookie; lifetime from cookie options
        AllowRefresh = true
    };

    // Claims carry how the user authenticated, for step-up policies [compose].
    List<Claim> extra =
    [
        new Claim("aspiready:auth_time", timeProvider.GetUtcNow().ToUnixTimeSeconds().ToString()),
        new Claim("aspiready:totp", passkeyOnly ? "0" : "1"),
        new Claim("aspiready:session_kind", "full")
    ];

    await signInManager.SignInWithClaimsAsync(user, properties, extra);
}
```

- [docs] `SignInWithClaimsAsync(TUser, AuthenticationProperties, IEnumerable<Claim>)` exists; it signs the user in with additional claims. The claims are written into the cookie ticket.
- Alternative `SignInAsync(user, properties, authenticationMethod: "pk")` adds an authentication-method claim [verify: whether it adds `amr`].
- Do not put TOTP-passed state in a claim and then trust it for sensitive operations: use a fresh grant (below). The `aspiready:totp` claim is only informational.
- The application cookie never exists in a half-authenticated state. If the process dies between the steps, the user simply restarts.

## Alternative: subclass `SignInManager<TUser>` [compose, verify]

`SignInOrTwoFactorAsync` is `protected virtual`. A subclass could call it after `PerformPasskeyAssertionAsync` so that Identity stores the user in the two-factor user-id cookie, and then public `TwoFactorAuthenticatorSignInAsync(code, isPersistent, rememberClient)` completes sign-in including lockout handling. Costs: an undocumented use of a protected hook, and the "remember this machine" cookie must be disabled (`rememberClient: false`) because this project requires TOTP on every sign-in. The docs do not describe this combination. Prefer the own-ticket design above unless the team accepts that risk, and cover it with tests.

## Single-use sensitive-operation grants [compose]

Goal: before a sensitive operation, the actor proves possession again (fresh passkey assertion, plus TOTP when enabled) and receives a token usable once, only for this actor, organization, action and resource, only for a short time.

Data (Valkey, key `auth:grant:{grantId}`, TTL 3 minutes; durable audit row in PostgreSQL):

```csharp
public sealed record SensitiveGrant(
    string GrantId,
    string ActorUserId,
    string OrganizationId,
    string Action,          // e.g. "org.delete", "account.email.change", "passkey.remove"
    string ResourceId,      // e.g. org id, passkey credential id, new e-mail hash
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    string State);          // "pending" -> "granted" -> consumed (deleted)
```

Flow:

1. `POST /api/sensitive/begin { action, organizationId, resourceId }` (authenticated, antiforgery). The Core handler checks the actor may attempt the action. Store a `pending` grant. Call `MakePasskeyRequestOptionsAsync(actorUser)` (user supplied: allow list restricted to the actor's passkeys) and return `{ grantId, options }`.
2. `POST /api/sensitive/complete { grantId, credentialJson, totp? }`:
   - Load pending grant; check `ActorUserId` equals `User.GetUserId()`; check not expired (`TimeProvider`).
   - `PerformPasskeyAssertionAsync(credentialJson)`; require `assertion.User.Id == actor`. Persist sign count via `AddOrUpdatePasskeyAsync`.
   - If TOTP is enabled: require and verify `totp` (same replay guard and attempt limits). A missing TOTP is a failure, not a "skip".
   - Change state to `granted` atomically (compare-and-set on `pending`), shorten TTL if desired. Return `{ grantId }` only. The client never receives anything it could forge.
3. The sensitive endpoint receives `X-Grant-Id` (or body field), then atomically `GETDEL`s the grant and compares action, organization, resource and actor with the request being executed, plus `State == "granted"` and `ExpiresAt > now`. Any mismatch fails and the grant is gone either way.
4. Write an audit record: who, what, when, grant id, outcome.

Rules:
- Bind everything the endpoint will act on. A grant for `passkey.remove` of credential A must not authorize removing credential B.
- Single use: consume before running the operation, so a crash cannot leave a reusable grant.
- A recovery session (restricted session kind) can never request or use a grant for operations outside its allow list.
- The pending passkey state cookie (from `MakePasskeyRequestOptionsAsync`) is one-time by Identity; the grant record adds the action binding Identity does not know about.
- Passkey signatures prove the user is present with user verification (`required`). They do not prove which action was approved; the server-side grant record is what binds the action. [compose]

Optional hardening [compose]: after a successful sensitive operation that changes credentials, call `UpdateSecurityStampAsync` and `RefreshSignInAsync` for the current session.

## Options for `IssueSessionAsync` storage

If device sessions must be listed and revocable, `SignInWithClaimsAsync` is paired with the `ITicketStore` described in `cookies-sessions.md`. The store assigns the session id when the cookie is written; no extra step is needed in this flow, but add device metadata (user agent, IP hash) into the ticket properties or from `HttpContext` inside `StoreAsync(AuthenticationTicket, HttpContext, CancellationToken)`.

## Tests to write

- Passkey assertion alone never produces the application cookie when TOTP is enabled.
- Pending ticket: expires, single use, five failures delete it, ticket for user A cannot complete as user B.
- TOTP replay in the same 30 s window fails.
- Grant: wrong actor, wrong org, wrong action, wrong resource, expired, reused, and race (two parallel consumers; exactly one wins).
- Use `FakeTimeProvider` (`Microsoft.Extensions.Time.Testing`) for all expiry tests.

## Uncertainties

- [verify] No official flow for passkey + TOTP; everything above is composition.
- [verify] Member names/accessibility used only through API reference: `SignInWithClaimsAsync` overloads, `SignInAsync` `authenticationMethod` semantics, `TokenOptions.DefaultAuthenticatorProvider`.
- [verify] Whether subclassing `SignInManager<T>` to reach `SignInOrTwoFactorAsync` works with `AddSignInManager<T>()` in 10.0 without side effects.
- [verify] Property names on `PasskeyAssertionResult<TUser>`: confirmed in the API reference as `Succeeded`, `Failure`, `User`, `Passkey` (nullability not confirmed).
