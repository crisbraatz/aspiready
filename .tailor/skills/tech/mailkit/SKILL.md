---
name: mailkit
description: Use when writing or changing code that sends e-mail with MailKit 5.1 (5.1.1) and MimeKit.Core 5.1.1 - SmtpClient connection (StartTls / SslOnConnect), authentication, building MimeMessage with BodyBuilder (HTML plus text alternative), cancellation and timeouts, connection reuse, classifying SMTP errors as transient or permanent for Wolverine durable retry, keeping recipients and content out of logs, per-language templates and local testing with Mailpit.
---

# MailKit 5.1 / MimeKit

MailKit (MIT, .NET Foundation) provides `SmtpClient`; MimeKit builds the message. NuGet `MailKit` 5.1.1 targets .NET 8 / .NET 10 and depends on `MimeKit.Core` 5.1.1. Sources: see SOURCE.md. Depth in `references/`.

## Project rules

1. Mail is sent only from the Worker, inside a Wolverine handler fed by the outbox. The handler never swallows errors: it lets transient failures throw so Wolverine retries durably, and it handles permanent failures explicitly (see `references/errors-and-retry.md`).
2. SMTP settings (host, port, `SecureSocketOptions`, user, from address) live in options bound per environment. The password comes from the secret store, never from appsettings in git.
3. Production and staging use `SecureSocketOptions.StartTls` (port 587) or `SslOnConnect` (port 465). Never `None`, never `StartTlsWhenAvailable` (the README says not recommended: a downgrade silently sends credentials and content in clear text). Only local Mailpit uses `None`.
4. Never set `ServerCertificateValidationCallback` to always return `true` (the README advises against it). Local Mailpit needs no TLS, so no bypass is needed.
5. Never log recipients, subject, body or the MailKit protocol log (`ProtocolLogger` records addresses, content and the AUTH exchange). Log only a message id, template name, language, attempt number and the SMTP status code.
6. Every call takes the `CancellationToken` supplied by Wolverine / host shutdown.
7. Every message has both `TextBody` and `HtmlBody`; subject and bodies come from the `.resx` template of the recipient language (en, pt-BR, es).

## Sender service

One scoped sender per message handled: connect, authenticate, send, disconnect. In a durable-outbox worker the volume is low and a fresh connection per send is simplest and avoids stale connections. `SmtpClient` is documented as reusable for many messages on one connection ("can noticeably improve performance"), but thread safety is not documented (UNVERIFIED), so never share one instance across concurrent handlers. If volume grows, use a pool or a single-reader batch handler that keeps one client and calls `NoOpAsync` / reconnects when `IsConnected` is false.

```csharp
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Aspiready.Worker.Email;

public sealed class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    private readonly SmtpOptions _options = options.Value;

    public async Task SendAsync(EmailContent content, CancellationToken cancellationToken)
    {
        MimeMessage message = BuildMessage(content);

        using SmtpClient client = new SmtpClient();
        client.Timeout = (int)_options.Timeout.TotalMilliseconds;

        await client.ConnectAsync(
            _options.Host, _options.Port, _options.SecureSocketOptions, cancellationToken);

        if (!string.IsNullOrEmpty(_options.UserName))
        {
            await client.AuthenticateAsync(_options.UserName, _options.Password, cancellationToken);
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }

    private MimeMessage BuildMessage(EmailContent content)
    {
        MimeMessage message = new MimeMessage();
        message.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        message.To.Add(new MailboxAddress(content.RecipientName, content.RecipientAddress));
        message.Subject = content.Subject;

        BodyBuilder builder = new BodyBuilder
        {
            TextBody = content.TextBody,
            HtmlBody = content.HtmlBody,
        };
        message.Body = builder.ToMessageBody();

        return message;
    }
}
```

`SmtpClient.Timeout` is in milliseconds and covers network streaming operations; `Authenticate` is skipped locally because Mailpit runs without auth by default. `SendAsync` returns a `SendResult` in 5.0 (README example); its server response must not be logged verbatim because it may echo addresses.

## Building the message

- `BodyBuilder.TextBody` + `HtmlBody` + `ToMessageBody()` produces `multipart/alternative` (MimeKit docs, Creating Messages).
- Embedded images: `builder.LinkedResources.Add(...)` and reference `cid:{ContentId}`; prefer hosted or no images to keep messages small.
- Attachments via `builder.Attachments.Add(...)` only when required.
- Build the address with `new MailboxAddress(name, address)` (not string parsing of user input), so a malformed address fails fast. Validate the address at registration, not at send time.
- Links in e-mails (verification, reset) are absolute URLs built from the per-environment public origin, with the locale segment of the recipient.

## Errors

Summary (details and table in `references/errors-and-retry.md`):

| Exception | Meaning | Action |
|---|---|---|
| `SmtpCommandException` with 4xx `StatusCode` | server says try later (421, 450, 451, 452, 454) | rethrow, Wolverine retries |
| `SmtpCommandException` with 5xx `StatusCode` | permanent (550, 552, 553, 554...) | do not retry; mark message failed, alert |
| `SmtpProtocolException`, `IOException`, socket errors, timeout | connection lost, client must reconnect | rethrow, retry (new client per attempt) |
| `AuthenticationException` | wrong credentials or mechanism | do not retry per message; operational alert (configuration) |
| `SslHandshakeException` | certificate or TLS version problem | operational alert; never bypass validation |
| `OperationCanceledException` | shutdown or cancellation | rethrow untouched |

## Local development with Mailpit

Container `axllent/mailpit:v1.35.1` (pinned version tag): SMTP on 1025 with no encryption or auth by default, web UI on 8025 (basic-auth protected in Aspiready). In Aspire, expose 1025 only to the Worker network and publish 8025 for developers. Settings for local: host `mailpit`, port 1025, `SecureSocketOptions.None`, no credentials. Mailpit can enable STARTTLS with `MP_SMTP_TLS_CERT` / `MP_SMTP_TLS_KEY`, and auth with `MP_SMTP_AUTH` or `MP_SMTP_AUTH_ACCEPT_ANY` / `MP_SMTP_AUTH_ALLOW_INSECURE` for testing (see `references/mailpit.md`). Integration tests may query its REST API (`/api/v1/`) to assert delivery.

## Release notes (5.1.0–5.1.1)

- Depends on `MimeKit.Core` `5.1.1` (stricter parsing for bare mailbox addresses lacking a domain).
- `5.1.1` security and cancellation hardening: SCRAM authentication rejects server iteration counts exceeding 2,000,000 and honors cancellation during key derivation; `SmtpClient` cleanly disconnects if authentication is cancelled while awaiting a SASL response (reconnect before sending further commands); HTTPS proxy connections use the proxy hostname for TLS SNI/certificate validation and properly bracket IPv6 targets.

## Checklist

- [ ] Options validated at startup (host, port, from address) with `ValidateOnStart`.
- [ ] No `ProtocolLogger`, no address or body in log templates.
- [ ] Both text and HTML parts; templates exist for en, pt-BR, es.
- [ ] 4xx rethrown, 5xx classified permanent, tests cover both.
- [ ] `CancellationToken` passed to every MailKit async call.

## References

- [MailKit Repository & Releases](https://github.com/jstedfast/MailKit) — Version: MailKit 5.1.1 — Verified: 2026-12-18
- [NuGet — MailKit](https://www.nuget.org/packages/MailKit) — Version: 5.1.1 (MimeKit.Core 5.1.1) — Verified: 2026-12-18
- [MimeKit Documentation — Creating Messages & SmtpClient API](https://www.mimekit.net/docs/html/T_MailKit_Net_Smtp_SmtpClient.htm) — Version: 5.1.x — Verified: 2026-12-01
- [Mailpit Documentation](https://mailpit.axllent.org/docs/) — Version: v1.35.1 — Verified: 2026-12-01
