using System.Globalization;
using System.Net;
using System.Resources;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Site;

using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;

public sealed class SecurityNotificationEmailComposer(IOptions<SiteOptions> site)
{
    private static readonly ResourceManager Resources = new(
        $"{typeof(SecurityNotificationEmailComposer).Namespace}.SecurityNotificationEmail",
        typeof(SecurityNotificationEmailComposer).Assembly);

    public EmailContent Compose(string recipientAddress, string recipientName, string language, SecurityNotificationKind kind, DateTimeOffset occurredAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipientAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(recipientName);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        CultureInfo culture = CultureInfo.GetCultureInfo(language);
        string link = BuildLink(language);
        string productName = ProductIdentity.Current.Display;

        string subject = Resource($"Subject.{kind}", culture);
        string greeting = string.Format(culture, Resource("Greeting", culture), recipientName);
        string body = string.Format(culture, Resource($"Body.{kind}", culture), productName);
        string time = string.Format(culture, Resource("Time", culture), occurredAt.UtcDateTime);
        string action = Resource("Action", culture);
        string notYou = Resource("NotYou", culture);
        string footer = string.Format(culture, Resource("Footer", culture), productName);

        string text = string.Join(
            Environment.NewLine + Environment.NewLine,
            greeting,
            body,
            time,
            $"{action}: {link}",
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
            <p>{WebUtility.HtmlEncode(time)}</p>
            <p><a href="{WebUtility.HtmlEncode(link)}">{WebUtility.HtmlEncode(action)}</a></p>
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

    private string BuildLink(string language)
    {
        string origin = site.Value.PublicUrl.GetLeftPart(UriPartial.Authority);

        return $"{origin}/{language}/account/security";
    }
}