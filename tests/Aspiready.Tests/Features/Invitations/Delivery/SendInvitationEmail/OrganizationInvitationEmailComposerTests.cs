using System.Globalization;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;

using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Features.Invitations.Delivery.SendInvitationEmail;

[Trait("Category", "Unit")]
public sealed class OrganizationInvitationEmailComposerTests
{
    private static InvitationEmailComposer Composer { get; } = new(Options.Create(new SiteOptions { PublicUrl = new Uri("https://aspiready.example.test/ignored/path") }));

    [Theory]
    [InlineData("en", "invited to administer Acme Learning on {0}", "This link expires in 24 hours.")]
    [InlineData("pt-BR", "administrar Acme Learning no {0}", "Este link expira em 24 horas.")]
    [InlineData("es", "administrar Acme Learning en {0}", "Este enlace caduca en 24 horas.")]
    public void NamesTheOrganizationInTheBodyAndLinksToTheLocalizedInvitationPage(string language, string bodyPartTemplate, string expiry)
    {
        EmailContent content = Composer.ComposeForOrganization("person@example.test", language, "tok-en_123", 24, "Acme Learning");
        string bodyPart = string.Format(CultureInfo.InvariantCulture, bodyPartTemplate, ProductIdentity.Current.Display);

        Assert.Contains(bodyPart, content.TextBody, StringComparison.Ordinal);
        Assert.Contains(bodyPart, content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains(expiry, content.TextBody, StringComparison.Ordinal);
        Assert.Contains($"https://aspiready.example.test/{language}/invitation#token=tok-en_123", content.TextBody, StringComparison.Ordinal);
        Assert.Contains($"href=\"https://aspiready.example.test/{language}/invitation#token=tok-en_123\"", content.HtmlBody, StringComparison.Ordinal);
        Assert.Equal("person@example.test", content.RecipientAddress);
    }

    [Fact]
    public void EscapesTheOrganizationNameInHtmlAndKeepsItOutOfTheSubject()
    {
        const string name = "<script>alert(1)</script> & \"Co\"";

        EmailContent content = Composer.ComposeForOrganization("person@example.test", "en", "token", 24, name);

        Assert.DoesNotContain("<script>", content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt; &amp; &quot;Co&quot;", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("script", content.Subject, StringComparison.Ordinal);
        Assert.DoesNotContain("Co", content.Subject, StringComparison.Ordinal);
    }

    [Fact]
    public void EverySupportedLanguageHasEveryTemplateKeyAndDistinctSubjectsWithoutTheName()
    {
        string[] subjects = [.. SupportedLanguage.All.Select(language => Composer.ComposeForOrganization("person@example.test", language, "token", 24, "Unique Name").Subject)];

        Assert.Equal(SupportedLanguage.All.Count, subjects.Distinct(StringComparer.Ordinal).Count());
        Assert.All(subjects, subject => Assert.DoesNotContain("Unique Name", subject, StringComparison.Ordinal));
    }

    [Fact]
    public void ABlankOrganizationNameIsRejected()
    {
        _ = Assert.Throws<ArgumentException>(() => Composer.ComposeForOrganization("person@example.test", "en", "token", 24, " "));
    }
}