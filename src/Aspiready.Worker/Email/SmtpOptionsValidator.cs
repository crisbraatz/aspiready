using System.Net.Mail;

using MailKit.Security;

using Microsoft.Extensions.Options;

namespace Aspiready.Worker.Email;

internal sealed class SmtpOptionsValidator(IHostEnvironment environment) : IValidateOptions<SmtpOptions>
{
    private const int MaxPort = 65535;

    public ValidateOptionsResult Validate(string? name, SmtpOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (string.IsNullOrWhiteSpace(options.Host))
        {
            failures.Add("Smtp__Host is required.");
        }

        if (options.Port is < 1 or > MaxPort)
        {
            failures.Add("Smtp__Port must be between 1 and 65535.");
        }

        if (!MailAddress.TryCreate(options.FromAddress, out _))
        {
            failures.Add("Smtp__FromAddress must be a valid e-mail address.");
        }

        if (options.Timeout <= TimeSpan.Zero)
        {
            failures.Add("Smtp__Timeout must be greater than zero.");
        }

        if (!IsAllowedSecurity(options.SecureSocketOptions))
        {
            failures.Add("Smtp__SecureSocketOptions must be StartTls or SslOnConnect (None is allowed only in Development).");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private bool IsAllowedSecurity(SecureSocketOptions security)
    {
        return security is SecureSocketOptions.StartTls or SecureSocketOptions.SslOnConnect
            || (security == SecureSocketOptions.None && environment.IsDevelopment());
    }
}