# TOTP and the recovery key

Markers: **[docs]** stated in pages read; **[compose]** project composition; **[verify]** unconfirmed.

Sources:
- https://learn.microsoft.com/aspnet/core/security/authentication/identity-enable-qrcodes?view=aspnetcore-10.0
- https://learn.microsoft.com/aspnet/core/security/authentication/mfa?view=aspnetcore-10.0
- https://learn.microsoft.com/aspnet/core/security/authentication/identity-api-authorization?view=aspnetcore-10.0 (`/manage/2fa` behavior, used only as a description of what Identity does)
- https://learn.microsoft.com/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.usermanager-1?view=aspnetcore-10.0

## Facts from the docs

- TOTP with authenticator apps is supported by default by Identity (Microsoft Authenticator, Google Authenticator). [docs]
- `AddDefaultIdentity` calls `AddDefaultTokenProviders`, which registers the TOTP provider. With `AddIdentityCore` call `AddDefaultTokenProviders()` yourself. [docs]
- `IdentityOptions.Tokens.AuthenticatorTokenProvider` is "the provider used to validate two-factor sign-ins with an authenticator". [docs]
- Tokens last 30 seconds; server and device clocks must be accurate, preferably NTP. [docs]
- "Keep the ASP.NET Core TOTP code secret. The user can enter the code multiple times and authenticate successfully before it expires." [docs]
- The templates do not generate QR codes. The docs use a client-side `qrcode.js` and a `data-url` attribute holding the authenticator URI. The site name in the URI must be URL encoded. [docs]
- UserManager methods (API reference): `GetAuthenticatorKeyAsync`, `ResetAuthenticatorKeyAsync`, `GenerateNewAuthenticatorKey` (base32 160-bit), `VerifyTwoFactorTokenAsync(user, tokenProvider, token)`, `SetTwoFactorEnabledAsync`, `GetTwoFactorEnabledAsync`, `GenerateNewTwoFactorRecoveryCodesAsync(user, number)`, `RedeemTwoFactorRecoveryCodeAsync`, `CountRecoveryCodesAsync`, `CreateTwoFactorRecoveryCode`, `SupportsUserAuthenticatorKey`, `SupportsUserTwoFactorRecoveryCodes`. [docs]
- `MapIdentityApi` `/manage/2fa` flow, for reference of the Identity shape: empty request returns the shared key; a second request with a TOTP and `enable: true` turns 2FA on and returns recovery codes; resetting the key disables 2FA until re-enabled. [docs]

## Enrolment [compose from documented APIs]

Requires a fresh sensitive-operation grant (passkey assertion; no TOTP exists yet).

```csharp
public async Task<TotpEnrolment> BeginAsync(ApplicationUser user)
{
    string? key = await userManager.GetAuthenticatorKeyAsync(user);
    if (string.IsNullOrEmpty(key))
    {
        await userManager.ResetAuthenticatorKeyAsync(user);
        key = await userManager.GetAuthenticatorKeyAsync(user);
    }

    string email = await userManager.GetEmailAsync(user) ?? user.Id;
    return new TotpEnrolment(FormatKey(key!), BuildOtpAuthUri("Aspiready", email, key!));
}

public static string BuildOtpAuthUri(string issuer, string account, string key)
{
    string i = Uri.EscapeDataString(issuer);
    string a = Uri.EscapeDataString(account);
    return $"otpauth://totp/{i}:{a}?secret={key}&issuer={i}&digits=6";
}
```

- The `otpauth://totp/{issuer}:{account}?secret={key}&issuer={issuer}&digits=6` format comes from the Identity UI template's `AuthenticatorUriFormat` and the public key-URI convention; the docs read for this skill only say the URI is built from the site name, e-mail and key. [verify]
- Render the QR code in the browser from the URI with a library bundled in the SPA (npm dependency, no CDN, no third-party service). The secret must not be sent to any third party. [compose; docs use a downloaded `qrcode.js`]
- Show the manual key (groups of four) for users who cannot scan.
- Do not mark TOTP as enabled yet. Until confirmed, `TwoFactorEnabled` stays false.

Confirm:

```csharp
public async Task<bool> ConfirmAsync(ApplicationUser user, string code)
{
    string normalized = code.Replace(" ", string.Empty).Replace("-", string.Empty);

    bool valid = await userManager.VerifyTwoFactorTokenAsync(
        user,
        userManager.Options.Tokens.AuthenticatorTokenProvider,
        normalized);

    if (!valid)
    {
        return false;
    }

    await userManager.SetTwoFactorEnabledAsync(user, true);
    await userManager.UpdateSecurityStampAsync(user);   // other sessions re-validate; keep this one
    return true;
}
```

After success: call `RefreshSignInAsync(user)` so the current session survives the stamp change. [compose]

## Verification at sign-in and sensitive operations

See `passkey-then-totp-flow.md`. Rules:
- Rate limit the endpoint and count failures with `AccessFailedAsync`; honor `IsLockedOutAsync`. [docs: methods exist; lockout defaults 5 attempts / 5 minutes are shown in identity-configuration]
- Add the replay guard (Valkey `SET key 1 NX EX 90`) because Identity accepts a valid code repeatedly inside its window. [compose]
- Never use "remember this browser/machine" (`RememberTwoFactorClientAsync`): the project requires TOTP on every sign-in. [compose]

## Disabling and resetting TOTP

- Disabling needs a fresh grant that includes a TOTP check.
- Steps: `SetTwoFactorEnabledAsync(user, false)`, `ResetAuthenticatorKeyAsync(user)` (old secret is dead), `UpdateSecurityStampAsync`, notify by e-mail. [compose]
- Lost authenticator device: recovery flow (below), which ends with TOTP disabled and a new enrolment offered.

## Identity recovery codes versus this project's recovery key

Identity [docs: API reference, `/manage/2fa` description]:
- `GenerateNewTwoFactorRecoveryCodesAsync(user, 10)` creates several one-time codes and invalidates earlier ones; `RedeemTwoFactorRecoveryCodeAsync` consumes one; `CountRecoveryCodesAsync` counts. `SignInManager.TwoFactorRecoveryCodeSignInAsync` signs in "without two factor authentication" using a code.
- The pages read do not say how the codes are stored (hashed or not) [verify].

Why not use them here: the project needs exactly one key, stored as a hash, whose use is part of a recovery with e-mail code, and that must not by itself sign in. `TwoFactorRecoveryCodeSignInAsync` bypasses the second factor, which conflicts with "recovery session is restricted". Therefore implement a project recovery key and do not call Identity's recovery-code APIs. [compose]

## Project recovery key [compose]

Format: 160 bits random, shown as groups, for example `ABCD-EFGH-JKLM-NPQR-STVW-XYZ2-3456-789A` (32 characters from a 30-character alphabet without ambiguous characters, about 157 bits).

Storage: table `recovery_keys(user_id PK, key_hash bytea, created_at, version)`. One row per user (primary key enforces "exactly one active key").

```csharp
public static class RecoveryKey
{
    private const string Alphabet = "ABCDEFGHJKMNPQRSTVWXYZ23456789";   // no I L O U 0 1 (example)

    public static string Generate()
    {
        Span<char> chars = stackalloc char[32];
        for (int i = 0; i < chars.Length; i++)
        {
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }
        return string.Create(39, chars.ToString(), static (span, raw) =>
        {
            int p = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                if (i > 0 && i % 4 == 0)
                {
                    span[p++] = '-';
                }
                span[p++] = raw[i];
            }
        });
    }

    public static byte[] Hash(string key)
    {
        string canonical = key.Replace("-", string.Empty).Replace(" ", string.Empty).ToUpperInvariant();
        return SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
    }

    public static bool Matches(string candidate, byte[] storedHash)
    {
        byte[] candidateHash = Hash(candidate);
        return CryptographicOperations.FixedTimeEquals(candidateHash, storedHash);
    }
}
```

Design notes:
- With 30 characters x 32 positions the key has about 157 bits of entropy, so a plain SHA-256 is acceptable (no low-entropy guessing). If you ever allow user-chosen or short keys, switch to a slow hash. [compose]
- `CryptographicOperations.FixedTimeEquals(ReadOnlySpan<byte>, ReadOnlySpan<byte>)` is a .NET base-class API, not documented in the pages read [verify the exact overload in the .NET API reference]. It requires equal lengths to be constant-time; both are 32 bytes here.
- Show once: generate at sign-up completion, show in the response of the same request, never store the plain value, never log it, no "view again".
- Rotation: needs a fresh grant. Replace the row (upsert) in one transaction; the old key is dead immediately. Audit it.
- Rate limit and lock on failures per account (Valkey counter) in addition to IP limits.

## Recovery flow [compose]

1. `POST /api/recovery/start { email }`. Always answer `202` with the same body whether or not the account exists. If it exists and is confirmed, send an e-mail code. Throttle per address and per IP.
2. E-mail code: 8 digits or 10 base32 characters from `RandomNumberGenerator`; store only a hash in Valkey with TTL 10 minutes, `attempts` counter max 5, single use. (Identity's data-protection token providers are stateless and not single use; do not use them for this code.) [compose; stateless nature is a known property of `DataProtectorTokenProvider`, validity governed by `TokenLifespan` per the accconfirm page]
3. `POST /api/recovery/verify { email, emailCode, recoveryKey }`. Both must be correct. Compare the code hash and the key hash in constant time. Do not reveal which one failed. On success: consume the e-mail code, count nothing as failure, issue a **restricted recovery session** (claim `aspiready:session_kind=recovery`, 15 minute absolute lifetime, `IsPersistent=false`) through `SignInWithClaimsAsync`.
4. Authorization: a policy `RecoverySessionOnly` allows only `POST /api/recovery/passkeys/options`, `POST /api/recovery/passkeys`, `POST /api/recovery/complete`. All other endpoints require `session_kind=full`. Implement by making the default authorization policy require `session_kind=full`. [compose]
5. Complete: attest the new passkey (`PerformPasskeyAttestationAsync`, ownership check against the recovering user id), `AddOrUpdatePasskeyAsync`, then remove all old passkeys (`GetPasskeysAsync` + `RemovePasskeyAsync`), disable TOTP (`SetTwoFactorEnabledAsync(false)` + `ResetAuthenticatorKeyAsync`), generate and show a new recovery key, `UpdateSecurityStampAsync` (ends every other session), sign out the recovery session, and require a normal sign-in. E-mail the user about the recovery.
6. Delay-based protection option: notify the old e-mail and optionally delay completion; project policy decision.

## Uncertainties

- [verify] The exact otpauth URI format string used by the Identity UI template; the QR page only shows how the URI is passed to the QR library.
- [verify] How Identity stores recovery codes; irrelevant here because the project uses its own key.
- [verify] Overloads of `CryptographicOperations.FixedTimeEquals` (not part of the pages read).
- [verify] Does `ResetAuthenticatorKeyAsync` also update the security stamp. Do not rely on it; call `UpdateSecurityStampAsync`.
