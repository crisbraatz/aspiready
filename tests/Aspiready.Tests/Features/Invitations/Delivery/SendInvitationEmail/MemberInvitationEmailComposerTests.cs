using System.Globalization;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;
using Aspiready.Core.Features.Organizations;

using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Features.Invitations.Delivery.SendInvitationEmail;

[Trait("Category", "Unit")]
public sealed class MemberInvitationEmailComposerTests
{
    private static InvitationEmailComposer Composer { get; } = new(Options.Create(new SiteOptions { PublicUrl = new Uri("https://aspiready.example.test/ignored/path") }));

    [Theory]
    [InlineData("en", MembershipRole.Administrator, "join Acme Learning on {0} as administrator", "This link expires in 24 hours.")]
    [InlineData("en", MembershipRole.Member, "join Acme Learning on {0} as member", "This link expires in 24 hours.")]
    [InlineData("pt-BR", MembershipRole.Administrator, "participar de Acme Learning no {0} como administrador(a)", "Este link expira em 24 horas.")]
    [InlineData("pt-BR", MembershipRole.Member, "participar de Acme Learning no {0} como membro", "Este link expira em 24 horas.")]
    [InlineData("es", MembershipRole.Administrator, "unirte a Acme Learning en {0} como administrador", "Este enlace caduca en 24 horas.")]
    [InlineData("es", MembershipRole.Member, "unirte a Acme Learning en {0} como miembro", "Este enlace caduca en 24 horas.")]
    public void NamesTheOrganizationAndTheLocalizedRoleAndLinksToTheLocalizedInvitationPage(string language, MembershipRole role, string bodyPartTemplate, string expiry)
    {
        EmailContent content = Composer.ComposeForMember("person@example.test", language, "tok-en_123", 24, "Acme Learning", role);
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

        EmailContent content = Composer.ComposeForMember("person@example.test", "en", "token", 24, name, MembershipRole.Member);

        Assert.DoesNotContain("<script>", content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt; &amp; &quot;Co&quot;", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("script", content.Subject, StringComparison.Ordinal);
    }

    [Fact]
    public void EverySupportedLanguageHasEveryTemplateKeyAndDistinctSubjectsWithoutTheName()
    {
        string[] subjects = [.. SupportedLanguage.All.Select(language => Composer.ComposeForMember("person@example.test", language, "token", 24, "Unique Name", MembershipRole.Member).Subject)];

        Assert.Equal(SupportedLanguage.All.Count, subjects.Distinct(StringComparer.Ordinal).Count());
        Assert.All(subjects, subject => Assert.DoesNotContain("Unique Name", subject, StringComparison.Ordinal));
    }

    [Fact]
    public void CarriesNoInviterDataAndABlankOrganizationNameIsRejected()
    {
        EmailContent content = Composer.ComposeForMember("person@example.test", "en", "token", 24, "Acme", MembershipRole.Member);

        Assert.DoesNotContain("administrator@example.test", content.TextBody, StringComparison.Ordinal);
        _ = Assert.Throws<ArgumentException>(() => Composer.ComposeForMember("person@example.test", "en", "token", 24, " ", MembershipRole.Member));
    }
}