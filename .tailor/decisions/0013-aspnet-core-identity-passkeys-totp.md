# 13. Use ASP.NET Core Identity with passkeys and TOTP

Status: Accepted · 2026-12-01

## Context
Sign-in must be phishing resistant and use no password, with a second factor and recovery.

## Decision
ASP.NET Core Identity 10 with native passkeys (user verification required, explicit `ServerDomain` per
environment, no attestation validation) and the native TOTP authenticator token provider. A custom flow
checks the passkey assertion, then TOTP, then creates the session; `PasskeySignInAsync` alone is not used.
Single-use grants for sensitive operations and a recovery key live in Core. Sessions use Secure, HttpOnly
cookies with antiforgery. The implementation arrives through `tailor-add-feature`.

## Alternatives
- Adding `Fido2.AspNet` 4.3.3 for attestation validation: rejected as unnecessary.

## Consequences
- No new dependency for authentication.
- Passkey behavior marked `[verify]` in the skill must be proven by tests.
