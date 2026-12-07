using System.Globalization;
using System.Net.Mail;

using Aspiready.Core.Common.Localization;

using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Platform.Support;

public sealed class SupportOptionsValidator : IValidateOptions<SupportOptions>
{
    public ValidateOptionsResult Validate(string? name, SupportOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (!string.IsNullOrWhiteSpace(options.Email) && !IsEmailAddress(options.Email))
        {
            failures.Add("Support__Email must be a valid e-mail address of at most 254 characters.");
        }

        if (!string.IsNullOrWhiteSpace(options.Link) && !IsWebAddress(options.Link))
        {
            failures.Add("Support__Url must be an absolute HTTP or HTTPS address.");
        }

        foreach (KeyValuePair<string, string> message in options.Message)
        {
            failures.AddRange(ValidateMessage(message.Key, message.Value));
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static IEnumerable<string> ValidateMessage(string language, string text)
    {
        if (!SupportedLanguage.All.Contains(language, StringComparer.OrdinalIgnoreCase))
        {
            yield return string.Create(CultureInfo.InvariantCulture, $"Support__Message__{language} is not a supported language (en, pt-BR, es).");
        }

        if (text.Length > SupportOptions.MessageMaxLength)
        {
            yield return string.Create(CultureInfo.InvariantCulture, $"Support__Message__{language} must not be longer than {SupportOptions.MessageMaxLength} characters.");
        }
    }

    private static bool IsEmailAddress(string email)
    {
        return email.Length <= SupportOptions.EmailMaxLength
            && MailAddress.TryCreate(email, out MailAddress? address)
            && string.Equals(address.Address, email, StringComparison.Ordinal);
    }

    private static bool IsWebAddress(string link)
    {
        return Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal) || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal));
    }
}