# Errors and retry classification

Sources:
- https://www.mimekit.net/docs/html/T_MailKit_Net_Smtp_SmtpCommandException.htm
- https://www.mimekit.net/docs/html/T_MailKit_Net_Smtp_SmtpProtocolException.htm
- https://www.mimekit.net/docs/html/T_MailKit_Net_Smtp_SmtpStatusCode.htm
- https://www.mimekit.net/docs/html/T_MailKit_Net_Smtp_SmtpClient.htm
- https://github.com/jstedfast/MailKit

## Documented facts

- `SmtpCommandException` (CommandException) is thrown when an SMTP command fails; properties `StatusCode`, `ErrorCode`, `Mailbox`. It "does not require the SmtpClient to be reconnected".
- `SmtpProtocolException` (ProtocolException) is "typically fatal and requires the SmtpClient to be reconnected".
- By default `SmtpClient` throws `SmtpCommandException` if the server rejects any recipient (README). Delivering to accepted recipients needs a custom `SmtpSendRequest` override of `OnRecipientNotAccepted()`. This project sends one recipient per message, so keep the default.
- `SmtpStatusCode` 4xx: ServiceNotAvailable 421, PasswordTransitionNeeded 432, MailboxBusy 450, ErrorInProcessing 451, InsufficientStorage 452, TemporaryAuthenticationFailure 454.
- 5xx: CommandUnrecognized 500, SyntaxError 501, CommandNotImplemented 502, BadCommandSequence 503, CommandParameterNotImplemented 504, AuthenticationRequired 530, AuthenticationMechanismTooWeak 534, AuthenticationInvalidCredentials 535, EncryptionRequiredForAuthenticationMechanism 538, MailboxUnavailable 550, UserNotLocalTryAlternatePath 551, ExceededStorageAllocation 552, MailboxNameNotAllowed 553, TransactionFailed 554.
- Certificate failures raise `SslHandshakeException` (FAQ).

## Classification (project convention)

The 4xx = temporary, 5xx = permanent split follows the SMTP reply-code convention and the grouping on the SmtpStatusCode page. Mapping to exceptions is this project's design, not documented MailKit behavior.

```csharp
using MailKit.Net.Smtp;

namespace Aspiready.Worker.Email;

public static class SmtpFailure
{
    public static bool IsTransient(Exception exception)
    {
        return exception switch
        {
            SmtpCommandException command => (int)command.StatusCode is >= 400 and < 500,
            SmtpProtocolException => true,
            IOException => true,
            System.Net.Sockets.SocketException => true,
            TimeoutException => true,
            _ => false,
        };
    }
}
```

Casting `StatusCode` to int relies on the enum values listed above (421, 450...). For `SmtpCommandException` carrying `ErrorCode` values such as a rejected recipient, the exact member names were not read: UNVERIFIED, check the SmtpErrorCode page before matching on them.

Whether a timeout surfaces as `TimeoutException`, `IOException` or `OperationCanceledException` is UNVERIFIED in the pages read; treat everything that is not cancellation by the supplied token as transient connection failure.

## Wolverine handler behavior

- Transient: rethrow; configure the retry policy (exponential backoff, a bounded number of attempts, then dead-letter) on the Wolverine side.
- Permanent: catch, record a failure state without recipient or content (message id, status code), do not rethrow so the outbox does not loop; if the failure is a recipient address problem, mark that address as undeliverable per the product rules.
- Authentication and TLS failures: they would fail every message; fail fast and raise an operational alert instead of burning retries on each message.
- Idempotency: a retry after an ambiguous failure (timeout after `DATA`) can duplicate the e-mail. Keep a sent-marker keyed by message id when duplicates matter.

## Logging

Allowed: message id, template name, language, attempt, exception type, SMTP status code (number). Forbidden: recipient, subject, body, exception messages that may contain the address (`SmtpCommandException.Mailbox` and `Message` can include it), `ProtocolLogger` output (contains addresses and the base64 AUTH exchange per the FAQ).
