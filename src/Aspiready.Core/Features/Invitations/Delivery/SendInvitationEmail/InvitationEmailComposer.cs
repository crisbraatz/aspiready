using System.Globalization;
using System.Net;
using System.Resources;

using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Site;

using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;

public sealed class InvitationEmailComposer(IOptions<SiteOptions> site)
{
    private static readonly ResourceManager Resources = new(
        $"{typeof(InvitationEmailComposer).Namespace}.InvitationEmail",
        typeof(InvitationEmailComposer).Assembly);

    public EmailContent Compose(string recipientAddress, string language, string token, int validityHours)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipientAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        CultureInfo culture = CultureInfo.GetCultureInfo(language);
        string link = BuildLink(language, token);

        string subject = Resource("InvitationEmail.Subject", culture);
        string greeting = Resource("InvitationEmail.Greeting", culture);
        string body = Resource("InvitationEmail.Body", culture);
        string action = Resource("InvitationEmail.Action", culture);
        string expiry = string.Format(culture, Resource("InvitationEmail.Expiry", culture), validityHours);
        string ignore = Resource("InvitationEmail.Ignore", culture);
        string footer = Resource("InvitationEmail.Footer", culture);

        string text = string.Join(
            Environment.NewLine + Environment.NewLine,
            greeting,
            body,
            $"{action}: {link}",
            expiry,
            ignore,
            footer);

        string html = string.Create(
            culture,
            $"""
            <!doctype html>
            <html lang="{WebUtility.HtmlEncode(language)}">
            <body>
            <p>{WebUtility.HtmlEncode(greeting)}</p>
            <p>{WebUtility.HtmlEncode(body)}</p>
            <p><a href="{WebUtility.HtmlEncode(link)}">{WebUtility.HtmlEncode(action)}</a></p>
            <p>{WebUtility.HtmlEncode(expiry)}</p>
            <p>{WebUtility.HtmlEncode(ignore)}</p>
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

    private string BuildLink(string language, string token)
    {
        string origin = site.Value.PublicUrl.GetLeftPart(UriPartial.Authority);

        return $"{origin}/{language}/invitation#token={token}";
    }
}