using System.Net.Sockets;

using Aspiready.Core.Common.Email;
using Aspiready.Worker.Email;

using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;

namespace Aspiready.Tests.Worker.Email;

[Trait("Category", "Unit")]
public sealed class SmtpFailureClassifierTests
{
    [Theory]
    [InlineData(SmtpStatusCode.ServiceNotAvailable)]
    [InlineData(SmtpStatusCode.MailboxBusy)]
    [InlineData(SmtpStatusCode.ErrorInProcessing)]
    public void FourHundredStatusCodesAreTransient(SmtpStatusCode status)
    {
        Exception? mapped = SmtpFailureClassifier.Map(new SmtpCommandException(SmtpErrorCode.MessageNotAccepted, status, "person@example.test rejected"));

        _ = Assert.IsType<TransientEmailDeliveryException>(mapped);
        AssertSanitized(mapped);
    }

    [Theory]
    [InlineData(SmtpStatusCode.MailboxUnavailable)]
    [InlineData(SmtpStatusCode.TransactionFailed)]
    [InlineData(SmtpStatusCode.UserNotLocalTryAlternatePath)]
    public void FiveHundredStatusCodesArePermanent(SmtpStatusCode status)
    {
        Exception? mapped = SmtpFailureClassifier.Map(new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, status, "person@example.test rejected"));

        _ = Assert.IsType<PermanentEmailDeliveryException>(mapped);
        AssertSanitized(mapped);
    }

    [Fact]
    public void ConnectionFailuresAreTransient()
    {
        _ = Assert.IsType<TransientEmailDeliveryException>(SmtpFailureClassifier.Map(new SmtpProtocolException("lost")), exactMatch: true);
        _ = Assert.IsType<TransientEmailDeliveryException>(SmtpFailureClassifier.Map(new IOException("lost")), exactMatch: true);
        _ = Assert.IsType<TransientEmailDeliveryException>(SmtpFailureClassifier.Map(new SocketException()), exactMatch: true);
        _ = Assert.IsType<TransientEmailDeliveryException>(SmtpFailureClassifier.Map(new TimeoutException()), exactMatch: true);
        _ = Assert.IsType<TransientEmailDeliveryException>(SmtpFailureClassifier.Map(new ServiceNotConnectedException()), exactMatch: true);
    }

    [Fact]
    public void AuthenticationAndTlsFailuresArePermanent()
    {
        _ = Assert.IsType<PermanentEmailDeliveryException>(SmtpFailureClassifier.Map(new AuthenticationException("bad credentials")), exactMatch: true);
    }

    [Fact]
    public void CancellationAndUnknownExceptionsAreNotMapped()
    {
        Assert.Null(SmtpFailureClassifier.Map(new OperationCanceledException()));
        Assert.Null(SmtpFailureClassifier.Map(new InvalidOperationException("bug")));
    }

    private static void AssertSanitized(Exception? mapped)
    {
        Assert.NotNull(mapped);
        Assert.Null(mapped.InnerException);
        Assert.DoesNotContain("example.test", mapped.Message, StringComparison.Ordinal);
    }
}