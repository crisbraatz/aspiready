---
name: aspnetcore-identity-passkeys
description: Use when implementing passwordless passkey (WebAuthn) sign-up and sign-in, optional TOTP required after the passkey, sensitive-operation re-authentication, a single recovery key, or session management with ASP.NET Core Identity 10 in an Angular SPA plus Minimal API app (cookie auth, antiforgery, Data Protection, rate limiting, TimeProvider). Not for password-based flows or MapIdentityApi.
---

# ASP.NET Core Identity 10: passkeys, TOTP, sessions (SPA + Minimal API)

Level 2 technology skill, generated from official Microsoft documentation (ASP.NET Core 10). See `SOURCE.md`.

## How to read this skill

Every rule carries one of three markers. Do not blur them.

- **[docs]** The behavior or API is stated in the Microsoft documentation read for this skill.
- **[compose]** This project combines documented APIs in a way the docs do not describe. Needs tests.
- **[verify]** Not confirmed by the pages read. Check the API reference before relying on it.

Depth lives in `references/`. Read the matching file before writing the code.

| Topic | File |
|---|---|
| Passkey APIs, options, SPA JSON caveats | `references/passkeys.md` |
| Passkey, then TOTP, then session; single-use sensitive grants | `references/passkey-then-totp-flow.md` |
| TOTP enrolment, verification, recovery key | `references/totp.md` |
| Cookies, expiry, SecurityStamp, device sessions | `references/cookies-sessions.md` |
| Antiforgery for Angular | `references/antiforgery-spa.md` |
| Data Protection keys | `references/data-protection.md` |
| Email confirmation and change | `references/email-confirmation-change.md` |

## Project decisions (fixed)

- No passwords. Users have no password hash. Passkey is the only primary factor.
- Passkey requires user verification: `UserVerificationRequirement = "required"`.
- TOTP is optional per account. When enabled, it is required after the passkey on every sign-in and every sensitive operation.
- Exactly one active recovery key per account, stored as a hash, shown once.
- Recovery needs an e-mail code plus the recovery key and yields a restricted recovery session only.
- Angular SPA is same origin behind Caddy. Cookie authentication only. No bearer tokens, no JWT.
- Valkey holds short-lived counters and single-use records. PostgreSQL holds durable data.

## Do not use `MapIdentityApi`

[docs] `MapIdentityApi` maps `/register`, `/login`, `/refresh`, `/confirmEmail`, `/resendConfirmationEmail`, `/forgotPassword`, `/resetPassword`, `/manage/2fa`, `/manage/info`. All of them are password-centric, and the docs say the built-in API is "meant primarily for simple scenarios" and is not a full-featured identity service. It has no passkey endpoints and no way to insert a TOTP step after a passkey.
Use `AddIdentityCore<TUser>()` + `AddSignInManager()` + `AddDefaultTokenProviders()` and write your own thin endpoints. Sources: identity-api-authorization, passkeys.

## Layering

- Api project: Minimal API endpoints, cookie scheme, antiforgery, rate limiting. Endpoints parse, call a handler, map the result. No business rules.
- Core project: Wolverine handlers hold rules (limits, who may do what, which step comes next). Core talks to an `IIdentityGateway` interface.
- Api (or an Infrastructure project) implements `IIdentityGateway` with `UserManager<T>` and `SignInManager<T>`. Identity types never leak into Core.

## Registration (Program.cs skeleton)

```csharp
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace Aspiready.Api;

public static class IdentityRegistration
{
    public static IServiceCollection AddAspireadyIdentity(
        this IServiceCollection services,
        IHostEnvironment environment)
    {
        services.AddDataProtection()
            .SetApplicationName("aspiready")
            .PersistKeysToDbContext<AppDbContext>();   // see references/data-protection.md

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();               // registers the authenticator (TOTP) provider

        services.Configure<IdentityPasskeyOptions>(options =>
        {
            options.ServerDomain = "app.example.com";                // set explicitly, never infer
            options.UserVerificationRequirement = "required";
            options.ResidentKeyRequirement = "required";             // discoverable: enables username-less sign-in
            options.AuthenticatorTimeout = TimeSpan.FromMinutes(3);
        });

        services.Configure<SecurityStampValidatorOptions>(options =>
            options.ValidationInterval = TimeSpan.FromMinutes(1));

        services.TryAddSingleton(TimeProvider.System);
        return services;
    }
}
```

- [docs] `AddIdentityCore<TUser>().AddEntityFrameworkStores<>().AddSignInManager()` is the registration shown in the passkeys article for custom handlers. `AddDefaultIdentity` calls `AddDefaultTokenProviders` internally; with `AddIdentityCore` you must call it yourself (mfa article).
- [docs] `IdentityPasskeyOptions` members: `AttestationConveyancePreference`, `AuthenticatorAttachment`, `AuthenticatorTimeout` (default 5 min), `ChallengeSize` (default 32), `IsAllowedAlgorithm`, `ResidentKeyRequirement`, `ServerDomain`, `UserVerificationRequirement`, `ValidateOrigin`, `VerifyAttestationStatement`.
- [verify] How the Identity cookies (`IdentityConstants.ApplicationScheme`, two-factor schemes) are registered without the Identity UI. The Blazor Web App template does it; `AddIdentityCookies` was not read in this run. Copy that registration and keep the SecurityStamp validator hooks.
- [docs] `ConfigureApplicationCookie` must be called after `AddIdentityCore` / `AddIdentity` / `AddDefaultIdentity`.

## Passkey sign-up (no password)

1. `POST /api/auth/signup/begin` with e-mail. Rate limited. Create a pending sign-up record (Valkey, TTL 10 min) with a new user id (GUID). Do not create the user yet [compose].
2. Call `signInManager.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity { Id, Name, DisplayName })` and return the JSON as `application/json` [docs].
3. `POST /api/auth/signup/complete` with `credentialJson`. Call `PerformPasskeyAttestationAsync(credentialJson)`. Check `Succeeded`. Check `attestationResult.UserEntity.Id` equals the pending record id [docs: ownership check is the app's duty].
4. `UserManager.CreateAsync(user)` (no password), `AddOrUpdatePasskeyAsync(user, attestationResult.Passkey)`. Send the confirmation e-mail. Do not sign in until the e-mail is confirmed [compose].
5. Generate the recovery key (see `references/totp.md`) and show it once.

## Passkey sign-in (with optional TOTP)

[docs] `PasskeySignInAsync(credentialJson)` validates and issues the application cookie in one call. It has no TOTP step, and the docs state "No built-in 2FA support: passkeys are treated as a primary authentication factor". Therefore:

- Account without TOTP: `PasskeySignInAsync` is acceptable.
- Account with TOTP: never call `PasskeySignInAsync`. Use `PerformPasskeyAssertionAsync` (validates, does not sign in), then verify TOTP, then sign in [compose]. Full recipe in `references/passkey-then-totp-flow.md`.

Because you cannot know whether the account has TOTP before the assertion identifies the user, always use the two-step path. Use `PasskeySignInAsync` nowhere in this project.

```csharp
public sealed record PasskeyAssertionOutcome(
    ApplicationUser User,
    bool RequiresTotp);

public async Task<PasskeyAssertionOutcome?> AssertAsync(string credentialJson)
{
    PasskeyAssertionResult<ApplicationUser> result =
        await _signInManager.PerformPasskeyAssertionAsync(credentialJson);

    if (!result.Succeeded || result.User is null)
    {
        return null;
    }

    // The sign count and flags changed; the docs say to store them.
    await _userManager.AddOrUpdatePasskeyAsync(result.User, result.Passkey!);

    bool totp = await _userManager.GetTwoFactorEnabledAsync(result.User);
    return new PasskeyAssertionOutcome(result.User, totp);
}
```

- [docs] `PasskeyAssertionResult<TUser>` has `Succeeded`, `Failure`, `User`, `Passkey`.
- [docs] The updated passkey (sign count, flags) is not stored automatically by `PerformPasskeyAssertionAsync`; call `AddOrUpdatePasskeyAsync`.
- [docs] `MakePasskeyRequestOptionsAsync(user)` with a user lists only that user's credentials; with `null` it produces username-less/conditional UI options. Use `null` to avoid user enumeration [compose].
- [docs] In 11.0+ docs `PasskeySignInAsync` returns `SignInResult.Failed` for missing or expired state; calling it without prior options throws `InvalidOperationException`. For 10.0 behavior [verify].

## Sensitive operations

Re-authenticate with a fresh passkey assertion, plus TOTP when enabled, immediately before the operation. Issue a single-use grant bound to actor, organization, action and resource. The sensitive endpoint consumes the grant atomically. Recipe in `references/passkey-then-totp-flow.md`. Typical operations: delete account, change e-mail, remove a passkey, disable TOTP, rotate recovery key, delete organization, change roles.

## Recovery

- One active recovery key per account. Generated server-side with `RandomNumberGenerator`, at least 128 bits, shown once, stored as a hash. Compare with `CryptographicOperations.FixedTimeEquals`. [compose]
- Recovery requires: e-mail code (single use, short TTL, attempt-limited) plus the recovery key. Success issues a restricted recovery session that can only register a new passkey and rotate the recovery key. [compose]
- Finishing recovery: add the new passkey, remove the old ones (`RemovePasskeyAsync`), disable or reset TOTP per policy, create a new recovery key, `UpdateSecurityStampAsync`. Details in `references/totp.md`.
- [docs] The passkeys article recommends, for passkey-only apps: recovery codes, e-mail recovery, multiple passkeys, and watching `UserPasskeyInfo.IsBackedUp` to prompt for more credentials.

## Sessions

- [docs] Identity has no session list or per-device revocation. `SecurityStamp` revokes all sessions of a user, at the next validation interval.
- Listing and ending individual device sessions needs a server-side store. Use `CookieAuthenticationOptions.SessionStore` with an `ITicketStore` that writes a session row (PostgreSQL) with device info, and sends only a session key in the cookie [docs for the interface, compose for the design]. See `references/cookies-sessions.md`.
- After a security change (passkey removed, TOTP toggled, e-mail changed), call `UpdateSecurityStampAsync` then `RefreshSignInAsync` for the current session so only the other sessions end [compose].

## CSRF

- Cookie auth needs antiforgery. [docs] `UseAntiforgery` validates only POST, PUT, PATCH, and only when the endpoint carries antiforgery metadata (form binding does by default). JSON endpoints are not covered automatically. Add an endpoint filter that calls `IAntiforgery.ValidateRequestAsync` on every unsafe method, including DELETE. See `references/antiforgery-spa.md`.
- Set `AddAntiforgery(o => o.HeaderName = "X-XSRF-TOKEN")` and issue a JavaScript-readable `XSRF-TOKEN` cookie. Angular sends the header by itself.

## Rate limiting

- [docs] `AddRateLimiter` / `UseRateLimiter` / `RequireRateLimiting`. Counters are in memory per instance; with several instances the real limit is multiplied.
- Apply named policies to every unauthenticated auth endpoint: sign-up begin/complete, passkey options, assertion, TOTP verify, recovery start/complete, e-mail code verify.
- Partition by client IP and, for account-targeted endpoints, additionally by account in Valkey (INCR + EXPIRE) so distributed guessing is limited. [compose]
- [docs] Partitioning by IP is spoofable and unbounded partitions are a DoS risk. Behind Caddy, configure forwarded headers with known proxies so `RemoteIpAddress` is the client [verify: forwarded headers page not read].
- Lockout: failed TOTP or recovery attempts call `AccessFailedAsync`; check `IsLockedOutAsync` first; a success calls `ResetAccessFailedCountAsync`. [docs: methods listed on UserManager]

## Time

Inject `TimeProvider`. Never call `DateTime.UtcNow` in Core or in token, grant or expiry logic. [docs] `FakeTimeProvider` from `Microsoft.Extensions.Time.Testing` is the documented test double. Pass `TimeProvider` to every class that issues or checks expiry (grants, e-mail codes, recovery keys, session store).

## Anti-patterns

- Calling `PasskeySignInAsync` for accounts that may have TOTP.
- Keeping passkey state in hidden fields or unprotected storage. [docs] Integrity, ownership and single-use are mandatory when you manage attestation state yourself.
- Inferring `ServerDomain` from the Host header. Set it.
- Using `.DisableAntiforgery()` on a cookie-authenticated endpoint. [docs]
- Storing the recovery key in plain text, or comparing hashes with `==`.
- Treating `SecurityStamp` as "log out one device". It logs out all.
- Letting Data Protection keys live only inside the container. Every restart then breaks cookies, passkey state, antiforgery and tokens.
- Letting a passkey in a recovery session count as a fresh sensitive-operation grant.
- Returning different responses for "unknown e-mail" and "known e-mail" on public endpoints.
- Trusting attestation. [docs] Attestation statements are not validated by default; do not use AAGUID for policy unless you add `VerifyAttestationStatement`.

## Resource limits

[docs] Limit passkeys per account and the length of passkey display names to avoid database exhaustion. Suggested: 10 passkeys, 64 characters. Enforce in Core handlers.

## Uncertainties (summary)

Collected in each reference file under "Uncertainties". The main ones: `IPasskeyHandler` availability in the 10.0 reference, exact Identity cookie registration without the UI, antiforgery metadata type for JSON endpoints, default `SecurityStampValidator` interval, and `amr` claim behavior of `SignInAsync(user, props, authenticationMethod)`.

## References

- [Microsoft Learn — ASP.NET Core Passkeys](https://learn.microsoft.com/aspnet/core/security/authentication/passkeys/?view=aspnetcore-10.0) — Version: ASP.NET Core 10 — Verified: 2026-12-01
- [Microsoft Learn — MFA, QR Codes & Identity Configuration](https://learn.microsoft.com/aspnet/core/security/authentication/mfa?view=aspnetcore-10.0) — Version: ASP.NET Core 10 — Verified: 2026-12-01
- [Microsoft Learn — Cookie Authentication, Antiforgery & Data Protection](https://learn.microsoft.com/aspnet/core/security/authentication/cookie?view=aspnetcore-10.0) — Version: ASP.NET Core 10 — Verified: 2026-12-01
- [Microsoft Learn — Rate Limiting & `TimeProvider`](https://learn.microsoft.com/aspnet/core/performance/rate-limit?view=aspnetcore-10.0) — Version: ASP.NET Core 10 / .NET 10 — Verified: 2026-12-01
- Full URL list: `SOURCE.md`.
