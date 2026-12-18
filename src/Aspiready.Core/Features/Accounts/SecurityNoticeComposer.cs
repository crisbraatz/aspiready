using System.Globalization;
using System.Net;
using System.Resources;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Features.Platform.Support;

namespace Aspiready.Core.Features.Accounts;

internal static class SecurityNoticeComposer
{
    public static EmailContent Compose(ResourceManager resources, string recipientAddress, string language, DateTimeOffset occurredAt, SupportOptions support)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentException.ThrowIfNullOrWhiteSpace(recipientAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        ArgumentNullException.ThrowIfNull(support);

        CultureInfo culture = CultureInfo.GetCultureInfo(language);

        string Resource(string key, CultureInfo resourceCulture)
        {
            return resources.GetString(key, resourceCulture)
                ?? throw new MissingManifestResourceException($"The e-mail resource '{key}' is missing.");
        }

        string productName = ProductIdentity.Current.Display;
        string subject = string.Format(culture, Resource("Subject", culture), productName);
        string greeting = Resource("Greeting", culture);
        string body = string.Format(culture, Resource("Body", culture), productName);
        string time = string.Format(culture, Resource("Time", culture), occurredAt.UtcDateTime);
        string notYou = Resource("NotYou", culture);
        string[] contacts = SupportContactLines.For(support, language, culture, Resource);
        string footer = string.Format(culture, Resource("Footer", culture), productName);

        string text = string.Join(
            Environment.NewLine + Environment.NewLine,
            [greeting, body, time, notYou, string.Join(Environment.NewLine, contacts), footer]);

        string contactsHtml = string.Concat(contacts.Select(line => string.Create(culture, $"<p>{WebUtility.HtmlEncode(line)}</p>{Environment.NewLine}")));

        string html = string.Create(
            culture,
            $"""
            <!doctype html>
            <html lang="{WebUtility.HtmlEncode(language)}">
            <body>
            <p>{WebUtility.HtmlEncode(greeting)}</p>
            <p>{WebUtility.HtmlEncode(body)}</p>
            <p>{WebUtility.HtmlEncode(time)}</p>
            <p>{WebUtility.HtmlEncode(notYou)}</p>
            {contactsHtml}<p>{WebUtility.HtmlEncode(footer)}</p>
            </body>
            </html>
            """);

        return new EmailContent(recipientAddress, subject, text, html);
    }
}