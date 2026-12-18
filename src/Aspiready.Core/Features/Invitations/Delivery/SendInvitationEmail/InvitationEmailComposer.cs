using System.Globalization;
using System.Net;
using System.Resources;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Organizations;

using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;

public sealed class InvitationEmailComposer(IOptions<SiteOptions> site)
{
    private const string InstallerTemplate = "InvitationEmail";

    private const string OrganizationTemplate = "OrganizationInvitationEmail";

    private const string MemberTemplate = "MemberInvitationEmail";

    private static readonly ResourceManager InstallerResources = new(
        $"{typeof(InvitationEmailComposer).Namespace}.{InstallerTemplate}",
        typeof(InvitationEmailComposer).Assembly);

    private static readonly ResourceManager OrganizationResources = new(
        $"{typeof(InvitationEmailComposer).Namespace}.{OrganizationTemplate}",
        typeof(InvitationEmailComposer).Assembly);

    private static readonly ResourceManager MemberResources = new(
        $"{typeof(InvitationEmailComposer).Namespace}.{MemberTemplate}",
        typeof(InvitationEmailComposer).Assembly);

    public EmailContent Compose(string recipientAddress, string language, string token, int validityHours)
    {
        return Build(InstallerResources, InstallerTemplate, recipientAddress, language, token, validityHours, bodyArguments: []);
    }

    public EmailContent ComposeForOrganization(string recipientAddress, string language, string token, int validityHours, string organizationName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(organizationName);

        return Build(OrganizationResources, OrganizationTemplate, recipientAddress, language, token, validityHours, bodyArguments: [organizationName]);
    }

    public EmailContent ComposeForMember(string recipientAddress, string language, string token, int validityHours, string organizationName, MembershipRole role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(organizationName);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        string roleName = Resource(MemberResources, $"{MemberTemplate}.Role.{role}", CultureInfo.GetCultureInfo(language));

        return Build(MemberResources, MemberTemplate, recipientAddress, language, token, validityHours, bodyArguments: [organizationName, roleName]);
    }

    private static string Resource(ResourceManager resources, string key, CultureInfo culture)
    {
        return resources.GetString(key, culture)
            ?? throw new MissingManifestResourceException($"The e-mail resource '{key}' is missing.");
    }

    private EmailContent Build(ResourceManager resources, string template, string recipientAddress, string language, string token, int validityHours, object[] bodyArguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipientAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        CultureInfo culture = CultureInfo.GetCultureInfo(language);
        string link = BuildLink(language, token);
        string productName = ProductIdentity.Current.Display;

        string subject = string.Format(culture, Resource(resources, $"{template}.Subject", culture), productName);
        string greeting = Resource(resources, $"{template}.Greeting", culture);
        string body = string.Format(culture, Resource(resources, $"{template}.Body", culture), [.. bodyArguments, productName]);
        string action = Resource(resources, $"{template}.Action", culture);
        string expiry = string.Format(culture, Resource(resources, $"{template}.Expiry", culture), validityHours);
        string ignore = Resource(resources, $"{template}.Ignore", culture);
        string footer = string.Format(culture, Resource(resources, $"{template}.Footer", culture), productName);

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

    private string BuildLink(string language, string token)
    {
        string origin = site.Value.PublicUrl.GetLeftPart(UriPartial.Authority);

        return $"{origin}/{language}/invitation#token={token}";
    }
}