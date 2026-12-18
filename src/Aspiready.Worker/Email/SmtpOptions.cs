using Aspiready.Core.Common.Branding;

using MailKit.Security;

namespace Aspiready.Worker.Email;

internal sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    public SecureSocketOptions SecureSocketOptions { get; set; } = SecureSocketOptions.StartTls;

    public string? UserName { get; set; }

    public string? Password { get; set; }

    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = ProductIdentity.Current.Display;

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
}