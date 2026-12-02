namespace Aspiready.Core.Common.Email;

public interface IEmailSender
{
    Task SendAsync(EmailContent content, CancellationToken cancellationToken);
}