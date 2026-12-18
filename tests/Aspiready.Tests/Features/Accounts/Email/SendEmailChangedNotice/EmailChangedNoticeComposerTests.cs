using System.Globalization;
using System.Net;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts.Email.SendEmailChangedNotice;
using Aspiready.Core.Features.Platform.Support;

namespace Aspiready.Tests.Features.Accounts.Email.SendEmailChangedNotice;

[Trait("Category", "Unit")]
public sealed class EmailChangedNoticeComposerTests
{
    private static readonly DateTimeOffset OccurredAt = new(2026, 12, 14, 9, 5, 0, TimeSpan.FromHours(-3));

    [Theory]
    [InlineData("en", "The e-mail address of your {0} account was changed", "Changed on 2026-12-14 12:05 UTC.", "If you did not make this change, contact support right away.", "Support e-mail: help@example.test")]
    [InlineData("pt-BR", "O e-mail da sua conta do {0} foi alterado", "Alterado em 14/12/2026 12:05 UTC.", "Se você não fez esta alteração, entre em contato com o suporte imediatamente.", "E-mail do suporte: help@example.test")]
    [InlineData("es", "Se cambió el correo electrónico de tu cuenta de {0}", "Cambiado el 14/12/2026 12:05 UTC.", "Si no hiciste este cambio, ponte en contacto con el soporte de inmediato.", "Correo electrónico de soporte: help@example.test")]
    public void ComposesTheLocalizedNoticeWithTheUtcTimeAndTheSupportContacts(string language, string subjectTemplate, string time, string notYou, string supportEmail)
    {
        SupportOptions support = new() { Email = "help@example.test", Link = "https://help.example.test/contact" };
        support.Message[language] = "We answer on weekdays.";

        EmailContent content = EmailChangedNoticeComposer.Compose("old@example.test", language, OccurredAt, support);
        string subject = string.Format(CultureInfo.InvariantCulture, subjectTemplate, ProductIdentity.Current.Display);

        Assert.Equal(subject, content.Subject);
        Assert.Equal("old@example.test", content.RecipientAddress);
        Assert.Contains(time, content.TextBody, StringComparison.Ordinal);
        Assert.Contains(notYou, content.TextBody, StringComparison.Ordinal);
        Assert.Contains(supportEmail, content.TextBody, StringComparison.Ordinal);
        Assert.Contains("https://help.example.test/contact", content.TextBody, StringComparison.Ordinal);
        Assert.Contains("We answer on weekdays.", content.TextBody, StringComparison.Ordinal);
        Assert.Contains(WebUtility.HtmlEncode(time), content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains($"lang=\"{language}\"", content.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutSupportContactsItTellsThePersonToAskTheAdministrator()
    {
        EmailContent content = EmailChangedNoticeComposer.Compose("old@example.test", "en", OccurredAt, new SupportOptions());

        Assert.Contains("Contact the administrator of this installation.", content.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Support e-mail", content.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void SupportValuesAreHtmlEncodedAndTheMessageOfAnotherLanguageIsNotUsed()
    {
        SupportOptions support = new() { Email = "help@example.test" };
        support.Message["en"] = "<b>Call</b> & wait";
        support.Message["es"] = "Solo en español";

        EmailContent content = EmailChangedNoticeComposer.Compose("old@example.test", "en", OccurredAt, support);

        Assert.Contains("&lt;b&gt;Call&lt;/b&gt; &amp; wait", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>Call</b>", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Solo en español", content.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void TheNoticeHasNoStateChangingLinkAndNoAnchorAndNeverRepeatsAnAddressOtherThanTheRecipientAndSupport()
    {
        foreach (string language in SupportedLanguage.All)
        {
            EmailContent content = EmailChangedNoticeComposer.Compose("old@example.test", language, OccurredAt, new SupportOptions { Email = "help@example.test" });

            Assert.DoesNotContain("http", content.TextBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("href", content.HtmlBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("old@example.test", content.Subject, StringComparison.Ordinal);
            Assert.DoesNotContain("old@example.test", content.TextBody, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EverySupportedLanguageHasEveryKeyAndADistinctSubject()
    {
        string[] subjects = [.. SupportedLanguage.All.Select(language => EmailChangedNoticeComposer.Compose("old@example.test", language, OccurredAt, new SupportOptions()).Subject)];

        Assert.Equal(SupportedLanguage.All.Count, subjects.Distinct(StringComparer.Ordinal).Count());
    }
}