using Aspiready.Core.Common.Email;

using MailKit;
using MailKit.Net.Smtp;

using Microsoft.Extensions.Options;

using MimeKit;

namespace Aspiready.Worker.Email;

internal sealed class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    private readonly SmtpOptions _options = options.Value;

    public async Task SendAsync(EmailContent content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        using MimeMessage message = BuildMessage(content);

        try
        {
            await DeliverAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (SmtpFailureClassifier.Map(exception) is not null)
        {
            throw SmtpFailureClassifier.Map(exception)!;
        }
    }

    private async Task DeliverAsync(MimeMessage message, CancellationToken cancellationToken)
    {
        using SmtpClient client = new()
        {
            Timeout = (int)_options.Timeout.TotalMilliseconds,
        };

        await client.ConnectAsync(_options.Host, _options.Port, _options.SecureSocketOptions, cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrEmpty(_options.UserName))
        {
            await client.AuthenticateAsync(_options.UserName, _options.Password ?? string.Empty, cancellationToken).ConfigureAwait(false);
        }

        _ = await client.SendAsync(new SendRequest(message), cancellationToken).ConfigureAwait(false);
        await client.DisconnectAsync(quit: true, cancellationToken).ConfigureAwait(false);
    }

    private MimeMessage BuildMessage(EmailContent content)
    {
        MimeMessage message = new();
        message.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        message.To.Add(MailboxAddress.Parse(content.RecipientAddress));
        message.Subject = content.Subject;

        BodyBuilder builder = new()
        {
            TextBody = content.TextBody,
            HtmlBody = content.HtmlBody,
        };
        message.Body = builder.ToMessageBody();

        return message;
    }
}