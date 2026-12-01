# Source

- **Origin**: official Microsoft Learn documentation, ASP.NET Core 10 views (`view=aspnetcore-10.0`; .NET API pages `view=aspnetcore-10.0` and `view=net-10.0`). URLs read:
  - https://learn.microsoft.com/aspnet/core/security/authentication/passkeys/?view=aspnetcore-10.0
  - https://learn.microsoft.com/aspnet/core/security/authentication/identity-api-authorization?view=aspnetcore-10.0
  - https://learn.microsoft.com/aspnet/core/security/authentication/identity-enable-qrcodes?view=aspnetcore-10.0
  - https://learn.microsoft.com/aspnet/core/security/authentication/mfa?view=aspnetcore-10.0
  - https://learn.microsoft.com/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0
  - https://learn.microsoft.com/aspnet/core/security/authentication/cookie?view=aspnetcore-10.0
  - https://learn.microsoft.com/aspnet/core/security/authentication/accconfirm?view=aspnetcore-10.0
  - https://learn.microsoft.com/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0 (first ~100,000 characters only)
  - https://learn.microsoft.com/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0
  - https://learn.microsoft.com/aspnet/core/performance/rate-limit?view=aspnetcore-10.0
  - https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.signinmanager-1?view=aspnetcore-10.0
  - https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.signinmanager-1.signinortwofactorasync?view=aspnetcore-10.0
  - https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.usermanager-1?view=aspnetcore-10.0
  - https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.identityconstants?view=aspnetcore-10.0
  - https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.identitypasskeyoptions?view=aspnetcore-10.0
  - https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.passkeyassertionresult-1?view=aspnetcore-10.0
  - https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.authentication.cookies.iticketstore?view=aspnetcore-10.0
  - https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.authentication.cookies.cookieauthenticationoptions.sessionstore?view=aspnetcore-10.0
  - https://learn.microsoft.com/dotnet/api/system.timeprovider?view=net-10.0
- **Owner**: Microsoft
- **License of generated text**: MIT (generated for this project from public documentation; no documentation text is copied verbatim beyond short code and API names)
- **Documentation version**: ASP.NET Core 10
- **Date**: 2026-12-01
- **Generated**: true
- **generatedFrom**: the exact URLs listed under Origin

## Notes on the generation

- The Microsoft Learn pages were served with `defaultMoniker: aspnetcore-11.0`; content blocks marked for 10.0 were followed where the page distinguishes versions (for example the 10.0 passkey JavaScript passes antiforgery `headers`).
- Marking convention used in the skill: **[docs]** confirmed by the pages above, **[compose]** project composition of documented APIs, **[verify]** not confirmed by the pages read.
- Not read (marked [verify] where relevant): ASP.NET Core "API endpoint authentication behavior", forwarded headers middleware, the remainder of the antiforgery page beyond ~100,000 characters, `IPasskeyHandler<TUser>` 10.0 API page, `TicketSerializer`, `AddIdentityCookies`, `CryptographicOperations` API page.
- Behavior of this skill's passkey, then TOTP, then session flow is composition by this project, not an official Microsoft pattern.

## Project precedence

- .NET 10, C# 14, Minimal APIs, Wolverine handlers in Core, Angular SPA same origin behind Caddy, PostgreSQL, Valkey for counters and single-use records. Where this skill and the project's Level 1 or style skills disagree, the project's rules win.
