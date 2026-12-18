using System.Globalization;
using System.Net;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Platform.Organizations.Notifications.SendOrganizationStatusNotificationEmail;

using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Features.Platform.Organizations.Notifications.SendOrganizationStatusNotificationEmail;

[Trait("Category", "Unit")]
public sealed class OrganizationStatusNotificationEmailComposerTests
{
    private static readonly DateTimeOffset OccurredAt = new(2026, 12, 2, 14, 5, 0, TimeSpan.FromHours(-3));

    private static OrganizationStatusNotificationEmailComposer Composer { get; } = new(Options.Create(new SiteOptions { PublicUrl = new Uri("https://aspiready.example.test/ignored/path") }));

    [Theory]
    [InlineData("en", OrganizationStatusNotificationKind.Suspended, "Acme Learning on {0} was suspended.")]
    [InlineData("en", OrganizationStatusNotificationKind.Reactivated, "Acme Learning on {0} was reactivated.")]
    [InlineData("pt-BR", OrganizationStatusNotificationKind.Suspended, "Acme Learning no {0} foi suspensa.")]
    [InlineData("pt-BR", OrganizationStatusNotificationKind.Reactivated, "Acme Learning no {0} foi reativada.")]
    [InlineData("es", OrganizationStatusNotificationKind.Suspended, "Acme Learning en {0} fue suspendida.")]
    [InlineData("es", OrganizationStatusNotificationKind.Reactivated, "Acme Learning en {0} fue reactivada.")]
    public void NamesTheOrganizationAndWhatChangedInEveryLanguageAndKind(string language, OrganizationStatusNotificationKind kind, string noticeTemplate)
    {
        EmailContent content = Composer.Compose("person@example.test", "Ana Person", language, "Acme Learning", kind, OccurredAt);
        string notice = string.Format(CultureInfo.InvariantCulture, noticeTemplate, ProductIdentity.Current.Display);

        Assert.Contains(notice, content.TextBody, StringComparison.Ordinal);
        Assert.Contains(WebUtility.HtmlEncode(notice), content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("Ana Person", content.TextBody, StringComparison.Ordinal);
        Assert.Contains($"lang=\"{language}\"", content.HtmlBody, StringComparison.Ordinal);
        Assert.Equal("person@example.test", content.RecipientAddress);
    }

    [Fact]
    public void ShowsTheUtcTimeAndLinksOnlyToTheLocalizedSiteHome()
    {
        EmailContent content = Composer.Compose("person@example.test", "Ana Person", "es", "Acme", OrganizationStatusNotificationKind.Suspended, OccurredAt);

        Assert.Contains("17:05", content.TextBody, StringComparison.Ordinal);
        Assert.Contains("UTC", content.TextBody, StringComparison.Ordinal);
        Assert.Contains("https://aspiready.example.test/es/", content.TextBody, StringComparison.Ordinal);
        Assert.Equal(1, content.HtmlBody.Split("href=", StringSplitOptions.None).Length - 1);
        Assert.DoesNotContain("ignored/path", content.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void EscapesTheOrganizationNameInHtmlAndKeepsItOutOfTheSubject()
    {
        const string name = "<script>alert(1)</script> & \"Co\"";

        EmailContent content = Composer.Compose("person@example.test", "Ana Person", "en", name, OrganizationStatusNotificationKind.Reactivated, OccurredAt);

        Assert.DoesNotContain("<script>", content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt; &amp; &quot;Co&quot;", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("script", content.Subject, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryLanguageAndKindHasItsOwnSubjectAndNoActorDataAppears()
    {
        string[] subjects =
        [
            .. SupportedLanguage.All.SelectMany(language => Enum.GetValues<OrganizationStatusNotificationKind>()
                .Select(kind => Composer.Compose("person@example.test", "Ana Person", language, "Unique Name", kind, OccurredAt).Subject)),
        ];

        Assert.Equal(SupportedLanguage.All.Count * Enum.GetValues<OrganizationStatusNotificationKind>().Length, subjects.Distinct(StringComparer.Ordinal).Count());
        Assert.All(subjects, subject => Assert.DoesNotContain("Unique Name", subject, StringComparison.Ordinal));
        _ = Assert.Throws<ArgumentException>(() => Composer.Compose("person@example.test", "Ana Person", "en", " ", OrganizationStatusNotificationKind.Suspended, OccurredAt));
    }
}