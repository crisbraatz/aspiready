using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;

using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Features.Accounts.Notifications.SendSecurityNotificationEmail;

[Trait("Category", "Unit")]
public sealed partial class SecurityNotificationEmailComposerTests
{
    private static readonly DateTimeOffset OccurredAt = new(2026, 12, 2, 14, 5, 0, TimeSpan.FromHours(-3));

    private static SecurityNotificationEmailComposer Composer { get; } = new(Options.Create(new SiteOptions { PublicUrl = new Uri("https://aspiready.example.test/ignored/path") }));

    [Theory]
    [InlineData("en", SecurityNotificationKind.TotpEnabled, "Two-step verification was turned on", "was turned on for your {0} account")]
    [InlineData("en", SecurityNotificationKind.TotpDisabled, "Two-step verification was turned off", "was turned off for your {0} account")]
    [InlineData("pt-BR", SecurityNotificationKind.TotpEnabled, "A verificação em duas etapas foi ativada", "foi ativada na sua conta do {0}")]
    [InlineData("pt-BR", SecurityNotificationKind.TotpDisabled, "A verificação em duas etapas foi desativada", "foi desativada na sua conta do {0}")]
    [InlineData("es", SecurityNotificationKind.TotpEnabled, "La verificación en dos pasos se activó", "se activó en tu cuenta de {0}")]
    [InlineData("es", SecurityNotificationKind.TotpDisabled, "La verificación en dos pasos se desactivó", "se desactivó en tu cuenta de {0}")]
    [InlineData("en", SecurityNotificationKind.AccountRecovered, "Your account was recovered", "was recovered with an e-mail code and your recovery key")]
    [InlineData("en", SecurityNotificationKind.RecoveryKeyRegenerated, "Your recovery key was replaced", "The previous key no longer works")]
    [InlineData("pt-BR", SecurityNotificationKind.AccountRecovered, "Sua conta foi recuperada", "foi recuperada com um código por e-mail")]
    [InlineData("pt-BR", SecurityNotificationKind.RecoveryKeyRegenerated, "Sua chave de recuperação foi substituída", "A chave anterior deixou de funcionar")]
    [InlineData("es", SecurityNotificationKind.AccountRecovered, "Tu cuenta fue recuperada", "fue recuperada con un código por correo electrónico")]
    [InlineData("es", SecurityNotificationKind.RecoveryKeyRegenerated, "Tu clave de recuperación fue reemplazada", "La clave anterior ya no funciona")]
    public void ComposesTheLocalizedSubjectAndNoticeForEveryLanguageAndKind(string language, SecurityNotificationKind kind, string subject, string noticeTemplate)
    {
        EmailContent content = Composer.Compose("person@example.test", "Ana Person", language, kind, OccurredAt);
        string notice = string.Format(CultureInfo.InvariantCulture, noticeTemplate, ProductIdentity.Current.Display);

        Assert.Equal(subject, content.Subject);
        Assert.Contains(notice, content.TextBody, StringComparison.Ordinal);
        Assert.Contains(WebUtility.HtmlEncode(notice), content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("Ana Person", content.TextBody, StringComparison.Ordinal);
        Assert.Contains($"lang=\"{language}\"", content.HtmlBody, StringComparison.Ordinal);
        Assert.Equal("person@example.test", content.RecipientAddress);
    }

    [Fact]
    public void EveryLanguageAndKindHasItsOwnSubject()
    {
        string[] subjects =
        [
            .. SupportedLanguage.All.SelectMany(language => Enum.GetValues<SecurityNotificationKind>().Select(kind => Composer.Compose("person@example.test", "Ana", language, kind, OccurredAt).Subject)),
        ];

        Assert.Equal(SupportedLanguage.All.Count * Enum.GetValues<SecurityNotificationKind>().Length, subjects.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData("en", SecurityNotificationKind.TotpEnabled)]
    [InlineData("pt-BR", SecurityNotificationKind.TotpEnabled)]
    [InlineData("es", SecurityNotificationKind.TotpEnabled)]
    [InlineData("en", SecurityNotificationKind.AccountRecovered)]
    [InlineData("pt-BR", SecurityNotificationKind.AccountRecovered)]
    [InlineData("es", SecurityNotificationKind.AccountRecovered)]
    [InlineData("en", SecurityNotificationKind.RecoveryKeyRegenerated)]
    [InlineData("pt-BR", SecurityNotificationKind.RecoveryKeyRegenerated)]
    [InlineData("es", SecurityNotificationKind.RecoveryKeyRegenerated)]
    public void TheOnlyLinkIsThePlainSecurityPageOfTheLanguage(string language, SecurityNotificationKind kind)
    {
        EmailContent content = Composer.Compose("person@example.test", "Ana Person", language, kind, OccurredAt);
        string expected = $"https://aspiready.example.test/{language}/account/security";

        string[] textLinks = [.. UrlPattern().Matches(content.TextBody).Select(match => match.Value)];

        Assert.Equal([expected], textLinks);
        Assert.Contains($"href=\"{expected}\"", content.HtmlBody, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(content.HtmlBody, "href=", RegexOptions.None, TimeSpan.FromSeconds(1)));
        Assert.DoesNotContain("token", content.TextBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheTimeIsShownInUtc()
    {
        EmailContent content = Composer.Compose("person@example.test", "Ana Person", "en", SecurityNotificationKind.TotpDisabled, OccurredAt);

        CultureInfo culture = CultureInfo.GetCultureInfo("en");
        string utc = string.Format(culture, "When: {0:f} UTC", OccurredAt.UtcDateTime);
        string offset = string.Format(culture, "When: {0:f} UTC", OccurredAt.DateTime);

        Assert.Contains(utc, content.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain(offset, content.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void TheNameIsEncodedInHtmlAndNothingElseOfTheAccountIsIncluded()
    {
        EmailContent content = Composer.Compose("person@example.test", "<b>Ana</b> & Co", "en", SecurityNotificationKind.TotpEnabled, OccurredAt);

        Assert.Contains("&lt;b&gt;Ana&lt;/b&gt; &amp; Co", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("person@example.test", content.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("person@example.test", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain(content.TextBody.Split(' '), word => Regex.IsMatch(word, @"^\d{6}$", RegexOptions.None, TimeSpan.FromSeconds(1)));
    }

    [GeneratedRegex(@"https?://\S+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex UrlPattern();
}