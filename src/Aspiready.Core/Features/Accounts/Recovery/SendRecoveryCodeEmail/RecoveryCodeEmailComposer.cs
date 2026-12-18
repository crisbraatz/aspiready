using System.Globalization;
using System.Net;
using System.Resources;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;

namespace Aspiready.Core.Features.Accounts.Recovery.SendRecoveryCodeEmail;

public static class RecoveryCodeEmailComposer
{
    private static readonly ResourceManager Resources = new(
        $"{typeof(RecoveryCodeEmailComposer).Namespace}.RecoveryCodeEmail",
        typeof(RecoveryCodeEmailComposer).Assembly);

    public static EmailContent Compose(string recipientAddress, string language, string code, int validityMinutes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipientAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        CultureInfo culture = CultureInfo.GetCultureInfo(language);
        string productName = ProductIdentity.Current.Display;

        string subject = string.Format(culture, Resource("Subject", culture), productName);
        string greeting = Resource("Greeting", culture);
        string body = string.Format(culture, Resource("Body", culture), productName);
        string codeLine = string.Format(culture, Resource("Code", culture), code);
        string validity = string.Format(culture, Resource("Validity", culture), validityMinutes);
        string notYou = Resource("NotYou", culture);
        string footer = string.Format(culture, Resource("Footer", culture), productName);

        string text = string.Join(
            Environment.NewLine + Environment.NewLine,
            greeting,
            body,
            codeLine,
            validity,
            notYou,
            footer);

        string html = string.Create(
            culture,
            $"""
            <!doctype html>
            <html lang="{WebUtility.HtmlEncode(language)}">
            <body>
            <p>{WebUtility.HtmlEncode(greeting)}</p>
            <p>{WebUtility.HtmlEncode(body)}</p>
            <p style="font-family: monospace; font-size: 1.5em; letter-spacing: 0.1em;">{WebUtility.HtmlEncode(codeLine)}</p>
            <p>{WebUtility.HtmlEncode(validity)}</p>
            <p>{WebUtility.HtmlEncode(notYou)}</p>
            <p>{WebUtility.HtmlEncode(footer)}</p>
            </body>
            </html>
            """);

        return new EmailContent(recipientAddress, subject, text, html);
    }

    private static string Resource(string key, CultureInfo culture)
    {
        return Resources.GetString(key, culture)
            ?? throw new MissingManifestResourceException($"The e-mail resource '{key}' is missing.");
    }
}