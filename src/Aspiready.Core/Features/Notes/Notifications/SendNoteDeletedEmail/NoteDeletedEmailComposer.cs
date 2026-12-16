using System.Globalization;
using System.Net;
using System.Resources;

using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Site;

using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Notes.Notifications.SendNoteDeletedEmail;

public sealed class NoteDeletedEmailComposer(IOptions<SiteOptions> site)
{
    private static readonly ResourceManager Resources = new(
        $"{typeof(NoteDeletedEmailComposer).Namespace}.NoteDeletedEmail",
        typeof(NoteDeletedEmailComposer).Assembly);

    public EmailContent Compose(string recipientAddress, string recipientName, string language, string organizationName, DateTimeOffset occurredAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipientAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(recipientName);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        ArgumentException.ThrowIfNullOrWhiteSpace(organizationName);

        CultureInfo culture = CultureInfo.GetCultureInfo(language);
        string link = BuildLink(language);

        string subject = Resource("Subject", culture);
        string greeting = string.Format(culture, Resource("Greeting", culture), recipientName);
        string body = string.Format(culture, Resource("Body", culture), organizationName);
        string time = string.Format(culture, Resource("Time", culture), occurredAt.UtcDateTime);
        string action = Resource("Action", culture);
        string footer = Resource("Footer", culture);

        string text = string.Join(
            Environment.NewLine + Environment.NewLine,
            greeting,
            body,
            time,
            $"{action}: {link}",
            footer);

        string html = string.Create(
            culture,
            $"""
            <!doctype html>
            <html lang="{WebUtility.HtmlEncode(language)}">
            <body>
            <p>{WebUtility.HtmlEncode(greeting)}</p>
            <p>{WebUtility.HtmlEncode(body)}</p>
            <p>{WebUtility.HtmlEncode(time)}</p>
            <p><a href="{WebUtility.HtmlEncode(link)}">{WebUtility.HtmlEncode(action)}</a></p>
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

    private string BuildLink(string language)
    {
        string origin = site.Value.PublicUrl.GetLeftPart(UriPartial.Authority);

        return $"{origin}/{language}/";
    }
}