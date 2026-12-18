using System.Globalization;
using System.Net;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Platform.Accounts.Notifications.SendAccountAdministrationNotificationEmail;

using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Features.Platform.Accounts.Notifications.SendAccountAdministrationNotificationEmail;

[Trait("Category", "Unit")]
public sealed class AccountAdministrationNotificationEmailComposerTests
{
    private static readonly DateTimeOffset OccurredAt = new(2026, 12, 2, 14, 5, 0, TimeSpan.FromHours(-3));

    private static AccountAdministrationNotificationEmailComposer Composer { get; } = new(Options.Create(new SiteOptions { PublicUrl = new Uri("https://aspiready.example.test/ignored/path") }));

    [Theory]
    [InlineData("en", AccountAdministrationNotificationKind.Blocked, "Your {0} account was blocked.")]
    [InlineData("en", AccountAdministrationNotificationKind.Unblocked, "Your {0} account was unblocked.")]
    [InlineData("en", AccountAdministrationNotificationKind.PlatformAdministratorGranted, "now has platform administrator access.")]
    [InlineData("en", AccountAdministrationNotificationKind.PlatformAdministratorRevoked, "no longer has platform administrator access.")]
    [InlineData("pt-BR", AccountAdministrationNotificationKind.Blocked, "Sua conta do {0} foi bloqueada.")]
    [InlineData("pt-BR", AccountAdministrationNotificationKind.Unblocked, "Sua conta do {0} foi desbloqueada.")]
    [InlineData("pt-BR", AccountAdministrationNotificationKind.PlatformAdministratorGranted, "agora tem acesso de administrador da plataforma.")]
    [InlineData("pt-BR", AccountAdministrationNotificationKind.PlatformAdministratorRevoked, "não tem mais acesso de administrador da plataforma.")]
    [InlineData("es", AccountAdministrationNotificationKind.Blocked, "Tu cuenta de {0} fue bloqueada.")]
    [InlineData("es", AccountAdministrationNotificationKind.Unblocked, "Tu cuenta de {0} fue desbloqueada.")]
    [InlineData("es", AccountAdministrationNotificationKind.PlatformAdministratorGranted, "ahora tiene acceso de administrador de la plataforma.")]
    [InlineData("es", AccountAdministrationNotificationKind.PlatformAdministratorRevoked, "ya no tiene acceso de administrador de la plataforma.")]
    public void SaysWhatChangedInEveryLanguageAndKind(string language, AccountAdministrationNotificationKind kind, string noticeTemplate)
    {
        EmailContent content = Composer.Compose("person@example.test", "Ana Person", language, kind, OccurredAt);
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
        EmailContent content = Composer.Compose("person@example.test", "Ana Person", "es", AccountAdministrationNotificationKind.Blocked, OccurredAt);

        Assert.Contains("17:05", content.TextBody, StringComparison.Ordinal);
        Assert.Contains("UTC", content.TextBody, StringComparison.Ordinal);
        Assert.Contains("https://aspiready.example.test/es/", content.TextBody, StringComparison.Ordinal);
        Assert.Contains("href=\"https://aspiready.example.test/es/\"", content.HtmlBody, StringComparison.Ordinal);
        Assert.Equal(1, content.HtmlBody.Split("href=", StringSplitOptions.None).Length - 1);
        Assert.DoesNotContain("ignored/path", content.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void EscapesTheRecipientNameInHtml()
    {
        const string name = "<script>alert(1)</script> & \"Co\"";

        EmailContent content = Composer.Compose("person@example.test", name, "en", AccountAdministrationNotificationKind.Unblocked, OccurredAt);

        Assert.DoesNotContain("<script>", content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt; &amp; &quot;Co&quot;", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("script", content.Subject, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryLanguageAndKindHasItsOwnSubject()
    {
        string[] subjects =
        [
            .. SupportedLanguage.All.SelectMany(language => Enum.GetValues<AccountAdministrationNotificationKind>()
                .Select(kind => Composer.Compose("person@example.test", "Ana Person", language, kind, OccurredAt).Subject)),
        ];

        Assert.Equal(SupportedLanguage.All.Count * Enum.GetValues<AccountAdministrationNotificationKind>().Length, subjects.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void BlankArgumentsAreRejected()
    {
        _ = Assert.Throws<ArgumentException>(() => Composer.Compose(" ", "Ana Person", "en", AccountAdministrationNotificationKind.Blocked, OccurredAt));
        _ = Assert.Throws<ArgumentException>(() => Composer.Compose("person@example.test", " ", "en", AccountAdministrationNotificationKind.Blocked, OccurredAt));
    }
}