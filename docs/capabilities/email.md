# Transactional email

All transactional emails are enqueued inside database transactions via Wolverine's PostgreSQL outbox and delivered asynchronously by `Aspiready.Worker` using MailKit `5.1.1` (ADR 0009). The API never talks to SMTP directly.

## Delivery pipeline and MailKit sender

- **Abstraction**: Handlers in `Aspiready.Core` depend on `IEmailSender.SendAsync(EmailContent, CancellationToken)`, where `EmailContent` carries `RecipientAddress`, `Subject`, `TextBody`, and `HtmlBody`.
- **SMTP implementation**: `SmtpEmailSender` (registered only in `Aspiready.Worker` via `EmailHostingExtensions.AddSmtpEmail`) builds multipart plain-text + HTML MIME messages with `MimeKit.BodyBuilder`, connects with `MailKit.Net.Smtp.SmtpClient` honoring `Smtp:Timeout`, authenticates when `Smtp:UserName` is set, sends, and disconnects cleanly.
- **Queues**: Nine dedicated RabbitMQ quorum queues carry ten email commands (`invitation-email`, `security-notification-email`, `membership-notification-email`, `note-notification-email`, `account-administration-notification-email`, `organization-status-notification-email`, `recovery-code-email`, `email-change-email`, and `account-deletion-email`). Only the running worker listens to these queues; `bootstrap` validates `SmtpOptions` and enqueues commands without listening.

## Local development with Mailpit

In local Aspire runs (`!IsPublishMode`), `Aspiready.AppHost` starts Mailpit (`v1.35.1` via `CommunityToolkit.Aspire.Hosting.MailPit` `17.0.0`) with a persistent `mailpit-data` volume, SMTP on port `1025`, and the web UI on port `8025`:

- **Basic authentication**: Mailpit protects its UI with `MP_UI_AUTH=aspiready:<mailpit-ui-password>`, where `mailpit-ui-password` is a persisted 24-character generated Aspire parameter visible under **Parameters** in the Aspire Dashboard.
- **Access**: Open `https://mailpit.localhost` (proxied by Caddy) or `http://localhost:8025` to inspect captured invitations, recovery codes, and security notices. AppHost automatically configures the worker with `Smtp__SecureSocketOptions=None` and `Smtp__FromAddress=no-reply@aspiready.localhost`.

## Three-language `.resx` templates and product branding

Every transactional email is localized in English (`*.resx`, neutral language), Brazilian Portuguese (`*.pt-BR.resx`), and Spanish (`*.es.resx`), across 12 template sets (36 `.resx` files) covering installer/organization/member invitations, recovery codes, email change codes and notices, security notifications, membership changes, account administration, organization status, account deletion, and note deletion.

- **Product identity**: Every composer formats subjects, bodies, and footers with `ProductIdentity.Current.Display`, read from the embedded root `product.json` (`"aspiready"` until renamed).
- **Multipart & encoding**: Every composer generates both plain-text and HTML (`<!doctype html><html lang="...">`) bodies, applying `WebUtility.HtmlEncode` to all interpolated values.
- **Language resolution**: `AccountEmailLanguage.Choose` forces `Localization:Language` when `Localization:Mode` is `"single"` and otherwise uses the recipient's account, invitation, or email-change language.

## `SmtpOptions` defaults and startup validation

`SmtpOptions` (`Smtp` section) is validated at startup by `SmtpOptionsValidator`:

| Config key (`Smtp:*`) | Default | Validation |
| --- | --- | --- |
| `Host` | `""` | Required, non-whitespace |
| `Port` | `587` | `1` to `65535` |
| `SecureSocketOptions` | `StartTls` | `StartTls` or `SslOnConnect`; `None` allowed only in `Development` |
| `UserName` | `null` | Optional; authentication skipped when empty |
| `Password` | `null` | Optional; supplied via secret store |
| `FromAddress` | `""` | Required valid email address (`MailAddress.TryCreate`) |
| `FromName` | `ProductIdentity.Current.Display` | Defaults to product display name from `product.json` |
| `Timeout` | `00:00:30` | Must be `> TimeSpan.Zero` |

## Transient vs permanent failure policies and PII-safe logging

`SmtpFailureClassifier.Map` classifies MailKit and network exceptions before Wolverine applies error handling:

- **Permanent (`PermanentEmailDeliveryException`)**: `SmtpCommandException` with status code `>= 500`, `AuthenticationException`, and `SslHandshakeException` -> moved straight to `wolverine-dead-letter-queue` (`.MoveToErrorQueue()`) with zero retries.
- **Transient (`TransientEmailDeliveryException`)**: `SmtpCommandException` with status code `< 500`, `SmtpProtocolException`, `ServiceNotConnectedException`, `ServiceNotAuthenticatedException`, `IOException`, `SocketException`, and `TimeoutException` -> retried via `.RetryWithCooldown(50ms, 100ms, 250ms).Then.ScheduleRetry(1m, 5m, 15m, 1h)`.
- **PII-safe logging**: Email handlers use source-generated `[LoggerMessage]` templates logging only non-PII IDs (`AccountId`, `InvitationId`, `RecoveryId`, `ChangeId`, `OrganizationId`), `Kind`/`Template`, `Language`, and attempt counts — never recipient addresses, names, invitation tokens, or verification codes. `SmtpFailureClassifier` emits sanitized exception messages with only the exception type or numeric SMTP status code so server responses echoing recipient addresses never leak into logs or dead-letter queues.

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Core/Common/Email/IEmailSender.cs` | Core delivery interface (`EmailContent`) |
| `src/Aspiready.Worker/Email/SmtpEmailSender.cs` | MailKit `5.1.1` SMTP client and MIME multipart builder |
| `src/Aspiready.Worker/Email/SmtpOptions.cs` | `Smtp` configuration keys and defaults |
| `src/Aspiready.Worker/Email/SmtpOptionsValidator.cs` | Startup validation (blocks `None` TLS outside Development) |
| `src/Aspiready.Worker/Email/SmtpFailureClassifier.cs` | Sanitizes and classifies transient vs permanent SMTP failures |
| `src/Aspiready.Core/Common/Branding/ProductIdentity.cs` | Loads `ProductIdentity.Current.Display` from `product.json` |
| `src/Aspiready.Core/Common/Localization/AccountEmailLanguage.cs` | Resolves email language in `single` vs `multi` localization mode |
| `src/Aspiready.Core/Features/Accounts/SecurityNoticeComposer.cs` | Shared text + HTML security notice composer |
| `src/Aspiready.Core/Infrastructure/Messaging/MessagingHostingExtensions.cs` | 9 email queues and Wolverine retry / dead-letter rules |
| `src/Aspiready.AppHost/Program.cs` | Local Mailpit (`v1.35.1`) with `MP_UI_AUTH` basic auth |
