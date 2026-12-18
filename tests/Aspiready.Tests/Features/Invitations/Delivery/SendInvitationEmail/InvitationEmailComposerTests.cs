using System.Globalization;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;

using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Features.Invitations.Delivery.SendInvitationEmail;

[Trait("Category", "Unit")]
public sealed class InvitationEmailComposerTests
{
    private static InvitationEmailComposer Composer { get; } = new(Options.Create(new SiteOptions { PublicUrl = new Uri("https://aspiready.example.test/ignored/path") }));

    [Theory]
    [InlineData("en", "Set up your {0} installation", "This link expires in 24 hours.")]
    [InlineData("pt-BR", "Configure sua instalação do {0}", "Este link expira em 24 horas.")]
    [InlineData("es", "Configura tu instalación de {0}", "Este enlace caduca en 24 horas.")]
    public void ComposesTheLocalizedSubjectExpiryAndLink(string language, string subjectTemplate, string expiry)
    {
        EmailContent content = Composer.Compose("person@example.test", language, "tok-en_123", 24);
        string subject = string.Format(CultureInfo.InvariantCulture, subjectTemplate, ProductIdentity.Current.Display);

        Assert.Equal(subject, content.Subject);
        Assert.Contains(expiry, content.TextBody, StringComparison.Ordinal);
        Assert.Contains(expiry, content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains($"https://aspiready.example.test/{language}/invitation#token=tok-en_123", content.TextBody, StringComparison.Ordinal);
        Assert.Contains($"href=\"https://aspiready.example.test/{language}/invitation#token=tok-en_123\"", content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains($"lang=\"{language}\"", content.HtmlBody, StringComparison.Ordinal);
        Assert.Equal("person@example.test", content.RecipientAddress);
    }

    [Fact]
    public void EverySupportedLanguageHasEveryTemplateKeyAndDistinctSubjects()
    {
        string[] subjects = [.. SupportedLanguage.All.Select(language => Composer.Compose("person@example.test", language, "token", 24).Subject)];

        Assert.Equal(SupportedLanguage.All.Count, subjects.Distinct(StringComparer.Ordinal).Count());
    }
}