# E-mail confirmation and e-mail change

Markers: **[docs]** stated in pages read; **[compose]** project composition; **[verify]** unconfirmed.

Sources:
- https://learn.microsoft.com/aspnet/core/security/authentication/accconfirm?view=aspnetcore-10.0
- https://learn.microsoft.com/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0
- https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.identity.usermanager-1?view=aspnetcore-10.0
- https://learn.microsoft.com/aspnet/core/security/authentication/identity-api-authorization?view=aspnetcore-10.0 (`/confirmEmail`, `/resendConfirmationEmail` behavior)

## Documented facts

- `SignInOptions.RequireConfirmedEmail` (default `false`) requires a confirmed e-mail to sign in. `UserOptions.RequireUniqueEmail` default `false`. [docs]
- `UserManager`: `GenerateEmailConfirmationTokenAsync(user)`, `ConfirmEmailAsync(user, token)`, `IsEmailConfirmedAsync(user)`, `GenerateChangeEmailTokenAsync(user, newEmail)`, `ChangeEmailAsync(user, newEmail, token)`, `FindByEmailAsync` (recommends `RequireUniqueEmail = true`), `SetEmailAsync`, `GetEmailAsync`. [docs: API reference]
- Token transport: the docs' scaffolded sample encodes the token for the URL with `WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code))`; the confirm page decodes it. [docs]
- Token lifetime: the built-in Identity user tokens have a one-day timeout. Change all with `Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(3))`. A dedicated lifespan for e-mail tokens uses a custom `DataProtectorTokenProvider<TUser>` registered in `IdentityOptions.Tokens.ProviderMap` and selected with `Tokens.EmailConfirmationTokenProvider` (also `Tokens.ChangeEmailTokenProvider`). [docs]
- E-mail sending: implement `IEmailSender` (`SendEmailAsync(toEmail, subject, message)`); the docs say to use an e-mail service rather than raw SMTP and to disable click tracking. Do not use production secrets in test/development. [docs]
- Enabling confirmation on a site with existing users locks them out; mark existing users confirmed or send confirmation mails. [docs]
- The default Identity UI "RegisterConfirmation" test link must be disabled in production (`DisplayConfirmAccountLink = false`). Not relevant to a custom API, but never expose a confirmation link in an API response. [docs]
- The docs' text of the default Identity UI uses `IEmailSender` from `Microsoft.AspNetCore.Identity.UI.Services` (Identity UI package). Without the UI, define your own port (`IEmailGateway`) in Core. [compose]

The pages read do not describe `GenerateChangeEmailTokenAsync` / `ChangeEmailAsync` beyond the API reference one-liners: "Generates an email change token for the specified user" and "Updates a users emails if the specified email change token is valid for the user." [docs]

## Sign-up confirmation [compose]

1. Sign-up completes with an unconfirmed user (no password) and a passkey (see `passkeys.md`).
2. `GenerateEmailConfirmationTokenAsync(user)` -> Base64Url encode -> link `https://app.example.com/confirm-email?uid={userId}&t={token}` (SPA route). Link text uses only the id and token, not the e-mail.
3. SPA route calls `POST /api/auth/confirm-email { userId, token }` (POST, not GET: link preview scanners and prefetchers would otherwise consume or trigger actions). The handler decodes and calls `ConfirmEmailAsync`.
4. Response never reveals whether the account exists in other cases (resend returns 202 uniformly).
5. Until confirmed: `RequireConfirmedEmail = true` blocks sign-in; the passkey assertion endpoint also checks `EmailConfirmed` explicitly because it does not go through `PasswordSignInAsync` [compose; the passkey docs do not mention the confirmation check].
6. Resend: rate limited per address and IP; cool-down 60 s; max 5 per hour (Valkey counters).

Token lifetime: confirmation tokens 1 day default is acceptable; use 24 h. Use `TimeProvider` in your own resend cool-downs.

## E-mail change [compose on documented APIs]

Goal: the old address stays the account address until the new one is confirmed; the old address is notified.

1. `POST /api/account/email/change { newEmail }` requires a fresh sensitive-operation grant bound to action `account.email.change` and the resource id = hash of the normalized new e-mail (`passkey-then-totp-flow.md`).
2. Validate the new address (format, not in use: `FindByEmailAsync`; answer identically whether used or not to avoid enumeration, and mail the existing owner a notice instead). Store a pending change `{userId, newEmailNormalized, createdAt}` (PostgreSQL row or Valkey with TTL 24 h). One pending change per user; a new request replaces it.
3. `GenerateChangeEmailTokenAsync(user, newEmail)` and send the link to the NEW address only.
4. Send a notice to the OLD address immediately: "A change to {masked new address} was requested", with a "this was not me" link that cancels the pending change and starts a security review (and optionally calls `UpdateSecurityStampAsync`). [compose]
5. `POST /api/account/email/confirm { userId, newEmail, token }` from the link. Requires the signed-in user to match (or at least verifies the token is for that user). Call `ChangeEmailAsync(user, newEmail, token)`. Until this succeeds the account keeps the old address, recovery e-mails go to the old address.
6. After success: send a second notice to the old address ("your address was changed"), call `UpdateSecurityStampAsync` and `RefreshSignInAsync` for the confirming session [compose], clear the pending record, audit.
7. Cool-down: block a second change for 24 h and block recovery to the new address for the same period [compose policy].

Unconfirmed expectations to pin down with tests (not stated in the pages read) [verify]:
- Whether `ChangeEmailAsync` also updates `UserName` when username equals the e-mail, marks the new address confirmed, and rotates the security stamp.
- That the change token is bound to the new e-mail value and the user's current security stamp (so a stamp change invalidates outstanding links).

## Recovery e-mail code (not an Identity token) [compose]

For account recovery use a project-specific single-use code stored hashed with attempts and TTL in Valkey (see `totp.md`). Do not use `GenerateEmailConfirmationTokenAsync` for it: those tokens are stateless Data Protection tokens, valid until `TokenLifespan` and reusable within it. [docs for lifespan; statelessness is compose and should be verified]

## Operational notes

- Data Protection keys must be stable (`data-protection.md`); otherwise sent links fail.
- Click tracking off in the mail provider [docs]; links must not pass through third-party redirectors.
- Mail templates in the language of the user; subject lines without tokens.
- Mail sending happens outside the request in a Wolverine message handler with retry; token generation happens in the handler that has the user loaded. [compose]

## Uncertainties

- [verify] Behavior details of `ChangeEmailAsync` (above).
- [verify] Name of the provider used for change-email tokens in 10.0 (`Tokens.ChangeEmailTokenProvider` is documented).
