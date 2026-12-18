using System.Globalization;
using System.Net;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts.Deletion.SendAccountDeletedEmail;
using Aspiready.Core.Features.Platform.Support;

namespace Aspiready.Tests.Features.Accounts.Deletion.SendAccountDeletedEmail;

[Trait("Category", "Unit")]
public sealed class AccountDeletedEmailComposerTests
{
    private static readonly DateTimeOffset OccurredAt = new(2026, 12, 14, 9, 5, 0, TimeSpan.FromHours(-3));

    [Theory]
    [InlineData("en", "Your {0} account was deleted", "Deleted on 2026-12-14 12:05 UTC.", "If you did not delete this account, contact support right away.", "Support e-mail: help@example.test")]
    [InlineData("pt-BR", "Sua conta do {0} foi excluída", "Excluída em 14/12/2026 12:05 UTC.", "Se você não excluiu esta conta, entre em contato com o suporte imediatamente.", "E-mail do suporte: help@example.test")]
    [InlineData("es", "Tu cuenta de {0} fue eliminada", "Eliminada el 14/12/2026 12:05 UTC.", "Si no eliminaste esta cuenta, ponte en contacto con el soporte de inmediato.", "Correo electrónico de soporte: help@example.test")]
    public void ComposesTheLocalizedConfirmationWithTheUtcTimeAndTheSupportContacts(string language, string subjectTemplate, string time, string notYou, string supportEmail)
    {
        SupportOptions support = new() { Email = "help@example.test", Link = "https://help.example.test/contact" };
        support.Message[language] = "We answer on weekdays.";

        EmailContent content = AccountDeletedEmailComposer.Compose("gone@example.test", language, OccurredAt, support);
        string subject = string.Format(CultureInfo.InvariantCulture, subjectTemplate, ProductIdentity.Current.Display);

        Assert.Equal(subject, content.Subject);
        Assert.Equal("gone@example.test", content.RecipientAddress);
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
        EmailContent content = AccountDeletedEmailComposer.Compose("gone@example.test", "en", OccurredAt, new SupportOptions());

        Assert.Contains("Contact the administrator of this installation.", content.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void SupportValuesAreHtmlEncoded()
    {
        SupportOptions support = new() { Email = "help@example.test" };
        support.Message["en"] = "<b>Call</b> & wait";

        EmailContent content = AccountDeletedEmailComposer.Compose("gone@example.test", "en", OccurredAt, support);

        Assert.Contains("&lt;b&gt;Call&lt;/b&gt; &amp; wait", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>Call</b>", content.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public void TheConfirmationHasNoLinkAndNeverRepeatsTheRecipientAddress()
    {
        foreach (string language in SupportedLanguage.All)
        {
            EmailContent content = AccountDeletedEmailComposer.Compose("gone@example.test", language, OccurredAt, new SupportOptions { Email = "help@example.test" });

            Assert.DoesNotContain("http", content.TextBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("href", content.HtmlBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("gone@example.test", content.Subject, StringComparison.Ordinal);
            Assert.DoesNotContain("gone@example.test", content.TextBody, StringComparison.Ordinal);
            Assert.DoesNotContain("gone@example.test", content.HtmlBody, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EverySupportedLanguageHasEveryKeyAndADistinctSubject()
    {
        string[] subjects = [.. SupportedLanguage.All.Select(language => AccountDeletedEmailComposer.Compose("gone@example.test", language, OccurredAt, new SupportOptions()).Subject)];

        Assert.Equal(SupportedLanguage.All.Count, subjects.Distinct(StringComparer.Ordinal).Count());
    }
}