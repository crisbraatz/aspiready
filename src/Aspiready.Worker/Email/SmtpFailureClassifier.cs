using System.Net.Sockets;

using Aspiready.Core.Common.Email;

using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;

namespace Aspiready.Worker.Email;

internal static class SmtpFailureClassifier
{
    private const int FirstPermanentStatusCode = 500;

    public static Exception? Map(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception switch
        {
            OperationCanceledException => null,
            SmtpCommandException command => MapCommand((int)command.StatusCode),
            AuthenticationException or SslHandshakeException => new PermanentEmailDeliveryException(
                $"SMTP delivery failed permanently ({exception.GetType().Name})."),
            SmtpProtocolException or ServiceNotConnectedException or ServiceNotAuthenticatedException or IOException or SocketException or TimeoutException =>
                new TransientEmailDeliveryException($"SMTP delivery failed transiently ({exception.GetType().Name})."),
            _ => null,
        };
    }

    private static Exception MapCommand(int statusCode)
    {
        return statusCode >= FirstPermanentStatusCode
            ? new PermanentEmailDeliveryException($"SMTP delivery failed permanently with status {statusCode}.")
            : new TransientEmailDeliveryException($"SMTP delivery failed transiently with status {statusCode}.");
    }
}