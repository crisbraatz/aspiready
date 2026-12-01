# Passkeys in ASP.NET Core Identity 10

Markers: **[docs]** stated in the pages read; **[compose]** project composition; **[verify]** not confirmed.

Sources:
- https://learn.microsoft.com/aspnet/core/security/authentication/passkeys/?view=aspnetcore-10.0
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.signinmanager-1?view=aspnetcore-10.0
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.usermanager-1?view=aspnetcore-10.0
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.identitypasskeyoptions?view=aspnetcore-10.0
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.passkeyassertionresult-1?view=aspnetcore-10.0

## Scope and limits [docs]

- Passkey support is "deliberately scoped to authentication scenarios", not a general WebAuthn library.
- Supported: add passkeys to existing accounts, passwordless account creation, passwordless sign-in.
- Limits: attestation statements are not validated by default; only the Blazor Web App template ships UI; passkeys are a primary factor, no built-in 2FA support.
- HTTPS is required for every passkey operation (state lives in encrypted, signed cookies). Configure HSTS.

## API surface

SignInManager<TUser> [docs: API reference]

| Method | Purpose |
|---|---|
| `MakePasskeyCreationOptionsAsync(PasskeyUserEntity)` | Returns the creation options JSON string. Stores attestation state in an authentication cookie. |
| `MakePasskeyRequestOptionsAsync(TUser)` | Returns assertion options JSON. With a user: allow list limited to that user. With `null`: username-less or conditional UI. Stores assertion state in a cookie. |
| `PerformPasskeyAttestationAsync(string credentialJson)` | Validates registration. Returns a `PasskeyAttestationResult` with `Succeeded`, `Failure.Message`, `Passkey`, `UserEntity`. |
| `PerformPasskeyAssertionAsync(string credentialJson)` | Validates sign-in without signing in. Returns `PasskeyAssertionResult<TUser>` with `Succeeded`, `Failure`, `User`, `Passkey`. |
| `PasskeySignInAsync(string credentialJson)` | Runs the assertion and signs in (application cookie). Do not use in this project; see the TOTP flow file. |

UserManager<TUser> [docs: API reference]

`AddOrUpdatePasskeyAsync(TUser, UserPasskeyInfo)`, `GetPasskeysAsync(TUser)`, `GetPasskeyAsync(TUser, byte[] credentialId)`, `RemovePasskeyAsync(TUser, byte[] credentialId)`, `FindByPasskeyIdAsync(byte[])`, property `SupportsUserPasskey`.

`UserPasskeyInfo` [docs]: credential id, public key, signature counter, `IsBackedUp`, backup eligibility, `Name` (display name), full attestation object (contains the AAGUID).

## Registration (add a passkey to a signed-in account) [docs]

```csharp
app.MapPost("/api/account/passkeys/options", async (
    HttpContext context,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager) =>
{
    ApplicationUser? user = await userManager.GetUserAsync(context.User);
    if (user is null)
    {
        return Results.Unauthorized();
    }

    string userId = await userManager.GetUserIdAsync(user);
    string userName = await userManager.GetUserNameAsync(user) ?? "User";

    string optionsJson = await signInManager.MakePasskeyCreationOptionsAsync(new()
    {
        Id = userId,
        Name = userName,
        DisplayName = userName
    });

    return TypedResults.Content(optionsJson, contentType: "application/json");
}).RequireAuthorization();

app.MapPost("/api/account/passkeys", async (
    PasskeyRegistrationRequest request,
    HttpContext context,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager) =>
{
    ApplicationUser? user = await userManager.GetUserAsync(context.User);
    if (user is null)
    {
        return Results.Unauthorized();
    }

    PasskeyAttestationResult attestation =
        await signInManager.PerformPasskeyAttestationAsync(request.CredentialJson);

    if (!attestation.Succeeded)
    {
        return Results.BadRequest("The passkey could not be verified.");
    }

    IdentityResult add = await userManager.AddOrUpdatePasskeyAsync(user, attestation.Passkey);
    return add.Succeeded ? Results.NoContent() : Results.BadRequest("The passkey could not be stored.");
}).RequireAuthorization();

public sealed record PasskeyRegistrationRequest(string CredentialJson);
```

Notes:
- The two requests share state through a cookie that `SignInManager` protects (Data Protection), reads once and signs out. [docs]
- After adding, let the user name the passkey: set `passkey.Name`, call `AddOrUpdatePasskeyAsync` again. [docs]
- Enforce a maximum number of passkeys and a maximum name length in the Core handler before calling Identity. [docs recommend; template enforces at app level]
- A passkey added from a signed-in session requires a fresh sensitive-operation grant in this project. [compose]

### Sign-up for a user that does not exist yet [compose]

The docs show registration for an authenticated user. For passwordless sign-up the "Supported scenarios" list says it is supported, but the page sections read show no code. Recommended composition:

1. Hold a pending record `{signupId, email, userId (new GUID), expiresAt}` in Valkey.
2. `MakePasskeyCreationOptionsAsync` with `Id = userId.ToString()`.
3. `PerformPasskeyAttestationAsync`; verify `UserEntity.Id` equals the pending `userId` (ownership check; see "Attestation state" below).
4. Only then `UserManager.CreateAsync(user)` and `AddOrUpdatePasskeyAsync`. No orphan users when the ceremony is abandoned.

## Authentication ceremony [docs]

```csharp
// 1) options
string optionsJson = await signInManager.MakePasskeyRequestOptionsAsync(null);   // username-less
// 2) browser: navigator.credentials.get(...), JSON.stringify(credential)
// 3) server
PasskeyAssertionResult<ApplicationUser> result =
    await signInManager.PerformPasskeyAssertionAsync(credentialJson);
if (result.Succeeded)
{
    await userManager.AddOrUpdatePasskeyAsync(result.User, result.Passkey);  // store sign count and flags
}
```

- With `PerformPasskeyAssertionAsync` "the updated passkey isn't automatically stored"; call `AddOrUpdatePasskeyAsync`. [docs]
- Assertion checks: signature with stored public key, challenge, user presence and verification flags, signature counter. [docs]
- Username-less sign-in needs discoverable credentials: set `ResidentKeyRequirement = "required"` at registration time. Existing non-discoverable passkeys then fail username-less sign-in. [compose; docs example uses "preferred"]
- A request-options endpoint that takes a username and returns an allow list reveals whether the account exists. Prefer `null` (no user). [compose]

## IdentityPasskeyOptions

| Property | Notes |
|---|---|
| `ServerDomain` | Effective Relying Party ID. Default `null`: derived from the request origin/Host. [docs] Set explicitly in production. Must match the domain where passkeys were registered or authentication fails. Changing it later orphans all passkeys. |
| `UserVerificationRequirement` | String: `"required"`, `"preferred"`, `"discouraged"`. [docs example uses `"required"`] This project: `"required"`. |
| `ResidentKeyRequirement` | String. [docs example: `"preferred"`] Discoverable credential preference. |
| `AuthenticatorTimeout` | `TimeSpan`, hint to the browser, default 5 minutes. |
| `ChallengeSize` | Bytes, default 32. |
| `AttestationConveyancePreference`, `AuthenticatorAttachment`, `IsAllowedAlgorithm` | Exist in the API reference (10.0). Defaults not read [verify]. |
| `VerifyAttestationStatement` | Async callback; attestation is not validated by default. Return `true`/`false`. Only for enterprise needs. |
| `ValidateOrigin` | Async callback with `context.Origin` and `context.HttpContext`. Default allows subdomains and blocks cross-origin iframes. |

Types of the callback parameters (`context`) and exact string constants for requirement values: only the usage in the docs examples was read [verify before use].

Host and domain rules [docs]:
- If `ServerDomain` is unset, the host header decides. Validate host headers in the hosting layer (Kestrel `AllowedHosts`, proxy) and configure `AllowedHosts` when forwarded headers are used.
- A passkey registered on `app.contoso.com` works on `*.app.contoso.com`. Do not serve untrusted content on subdomains of `ServerDomain`.
- Caddy terminates TLS: keep the public host name stable. A change of public domain invalidates passkeys.

## Attestation state and `IPasskeyHandler<TUser>` [docs]

`SignInManager` meets the three requirements (integrity, ownership, single use) for you by keeping the state in a Data Protection protected authentication cookie that is signed out on read, and by recording whether the state is for attestation or assertion.

Use `IPasskeyHandler<TUser>` (`MakeCreationOptionsAsync`, `MakeRequestOptionsAsync`, `PerformAttestationAsync`, `PerformAssertionAsync`) only when `SignInManager` cannot express the need (per-tenant options, other user source). If you call it directly you own: integrity (never expose state to the client unprotected), ownership (compare `UserEntity.Id` to the signed-in user), single use and short expiry. Failure lets an attacker register a passkey on someone else's account. Register a custom handler after the Identity services with `AddScoped<IPasskeyHandler<TUser>, CustomPasskeyHandler>()`; prefer wrapping `PasskeyHandler<TUser>`.

[verify] The page lists `IPasskeyHandler<TUser>` without a version restriction (monikers 10.0, 11.0, 12.0). The 10.0 API reference for it was not fetched. This project does not need it.

## Resource limits and recovery [docs]

- Limit passkeys per account and display-name length.
- Monitor `IsBackedUp` to prompt users to add a second credential.
- For passkey-only apps the docs suggest recovery codes, e-mail recovery and mandatory multiple passkeys.
- To revoke a vulnerable authenticator model, read the AAGUID from stored attestation objects. Reliable only if you validate attestation.

## Browser and JSON serialization caveats for a SPA [docs]

- 10.0 sample client code passes request `headers` into `fetch` for the options calls (used for antiforgery). Send `X-XSRF-TOKEN` there.
- The server returns options JSON; the browser parses it with `PublicKeyCredential.parseCreationOptionsFromJSON(optionsJson)` / `parseRequestOptionsFromJSON(optionsJson)` and calls `navigator.credentials.create({ publicKey })` / `navigator.credentials.get({ publicKey, mediation, signal })`.
- The credential is submitted as `JSON.stringify(credential)` (relies on `PublicKeyCredential.toJSON`).
- Some password managers implement `toJSON` incorrectly and throw `TypeError: Illegal invocation` / "Could not add a passkey: Illegal invocation". The docs' workaround serializes manually:

```javascript
function toBase64Url(value) {
  if (!value) { return undefined; }
  let bytes = value instanceof ArrayBuffer ? new Uint8Array(value)
            : Array.isArray(value) ? Uint8Array.from(value) : value;
  if (bytes instanceof Uint8Array) {
    let s = '';
    for (let i = 0; i < bytes.byteLength; i++) { s += String.fromCharCode(bytes[i]); }
    value = window.btoa(s);
  }
  if (typeof value !== 'string') { throw new Error('Could not convert to base64 string'); }
  return value.replace(/\+/g, '-').replace(/\//g, '_').replace(/=*$/g, '');
}

function credentialToJson(credential) {
  return JSON.stringify({
    authenticatorAttachment: credential.authenticatorAttachment,
    clientExtensionResults: credential.getClientExtensionResults(),
    id: credential.id,
    rawId: toBase64Url(credential.rawId),
    response: {
      attestationObject: toBase64Url(credential.response.attestationObject),
      authenticatorData: toBase64Url(credential.response.authenticatorData
        ?? credential.response.getAuthenticatorData?.() ?? undefined),
      clientDataJSON: toBase64Url(credential.response.clientDataJSON),
      publicKey: toBase64Url(credential.response.getPublicKey?.() ?? undefined),
      publicKeyAlgorithm: credential.response.getPublicKeyAlgorithm?.() ?? undefined,
      transports: credential.response.getTransports?.() ?? undefined,
      signature: toBase64Url(credential.response.signature),
      userHandle: toBase64Url(credential.response.userHandle),
    },
    type: credential.type,
  });
}
```

  The docs call this a temporary measure until the password manager is fixed. Keep it behind a small Angular helper so it can be removed.
- Send the credential to the API as a JSON string field (`{ "credentialJson": "..." }`), not as a nested object: the Identity methods take the raw JSON string. [docs: `PasskeyRegistrationRequest(string CredentialJson)`]
- Conditional UI (autofill) is supported by calling request options without a user and passing `mediation: "conditional"` [docs mention conditional UI; exact browser parameter usage is browser API, not MS docs].
- Passkeys need a secure context; use HTTPS in all environments, `localhost` for local development.

## Uncertainties

- [verify] `IPasskeyHandler<TUser>` presence in the 10.0 reference.
- [verify] Defaults of `AttestationConveyancePreference`, `AuthenticatorAttachment`, `IsAllowedAlgorithm`.
- [verify] Whether `PerformPasskeyAssertionAsync` rejects accounts with `TwoFactorEnabled`. The docs say passkeys are a primary factor and do not mention any 2FA check, so assume no.
- [verify] Behavior of `MakePasskeyRequestOptionsAsync(null)` when no discoverable credential exists.
