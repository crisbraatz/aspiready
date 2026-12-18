using System.Globalization;
using System.Net;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Notes.Notifications.SendNoteDeletedEmail;

using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Features.Notes.Notifications.SendNoteDeletedEmail;

[Trait("Category", "Unit")]
public sealed class NoteDeletedEmailComposerTests
{
    private static readonly DateTimeOffset OccurredAt = new(2026, 12, 2, 14, 5, 0, TimeSpan.FromHours(-3));

    private static NoteDeletedEmailComposer Composer { get; } = new(Options.Create(new SiteOptions { PublicUrl = new Uri("https://aspiready.example.test/ignored/path") }));

    [Theory]
    [InlineData("en", "An administrator of Acme Learning on {0} deleted a note you wrote.", "An administrator deleted a note you wrote")]
    [InlineData("pt-BR", "Um administrador de Acme Learning no {0} excluiu uma nota que você escreveu.", "Um administrador excluiu uma nota sua")]
    [InlineData("es", "Un administrador de Acme Learning en {0} eliminó una nota que escribiste.", "Un administrador eliminó una nota tuya")]
    public void NamesTheOrganizationAndWhatHappenedInEveryLanguage(string language, string noticeTemplate, string subject)
    {
        EmailContent content = Composer.Compose("person@example.test", "Ana Person", language, "Acme Learning", OccurredAt);
        string notice = string.Format(CultureInfo.InvariantCulture, noticeTemplate, ProductIdentity.Current.Display);

        Assert.Contains(notice, content.TextBody, StringComparison.Ordinal);
        Assert.Contains(WebUtility.HtmlEncode(notice), content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("Ana Person", content.TextBody, StringComparison.Ordinal);
        Assert.Contains($"lang=\"{language}\"", content.HtmlBody, StringComparison.Ordinal);
        Assert.Equal(subject, content.Subject);
        Assert.Equal("person@example.test", content.RecipientAddress);
    }

    [Fact]
    public void ShowsTheUtcTimeAndLinksOnlyToTheLocalizedSiteHome()
    {
        EmailContent content = Composer.Compose("person@example.test", "Ana Person", "es", "Acme", OccurredAt);

        Assert.Contains("17:05", content.TextBody, StringComparison.Ordinal);
        Assert.Contains("UTC", content.TextBody, StringComparison.Ordinal);
        Assert.Contains("https://aspiready.example.test/es/", content.TextBody, StringComparison.Ordinal);
        Assert.Contains("href=\"https://aspiready.example.test/es/\"", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("ignored/path", content.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void EscapesTheOrganizationNameInHtmlAndKeepsItOutOfEverySubject()
    {
        const string name = "<script>alert(1)</script> & \"Co\"";

        EmailContent content = Composer.Compose("person@example.test", "Ana Person", "en", name, OccurredAt);

        Assert.DoesNotContain("<script>", content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt; &amp; &quot;Co&quot;", content.HtmlBody, StringComparison.Ordinal);

        foreach (string language in SupportedLanguage.All)
        {
            Assert.DoesNotContain("Unique Name", Composer.Compose("person@example.test", "Ana Person", language, "Unique Name", OccurredAt).Subject, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void CarriesNoNoteDataAndNoActorAndBlankArgumentsAreRejected()
    {
        foreach (string language in SupportedLanguage.All)
        {
            EmailContent content = Composer.Compose("person@example.test", "Ana Person", language, "Acme", OccurredAt);

            Assert.DoesNotContain("Ana Administrator", content.TextBody, StringComparison.Ordinal);
            Assert.DoesNotContain("title", content.TextBody, StringComparison.OrdinalIgnoreCase);
        }

        _ = Assert.Throws<ArgumentException>(() => Composer.Compose("person@example.test", "Ana Person", "en", " ", OccurredAt));
        _ = Assert.Throws<ArgumentException>(() => Composer.Compose(" ", "Ana Person", "en", "Acme", OccurredAt));
    }
}