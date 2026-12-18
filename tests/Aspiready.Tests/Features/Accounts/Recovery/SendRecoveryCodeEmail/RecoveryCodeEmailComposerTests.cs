using System.Globalization;
using System.Net;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts.Recovery.SendRecoveryCodeEmail;

namespace Aspiready.Tests.Features.Accounts.Recovery.SendRecoveryCodeEmail;

[Trait("Category", "Unit")]
public sealed class RecoveryCodeEmailComposerTests
{
    [Theory]
    [InlineData("en", "Your {0} recovery code", "Your code: 042917", "expires in 15 minutes", "If you did not ask to recover your account")]
    [InlineData("pt-BR", "Seu código de recuperação do {0}", "Seu código: 042917", "expira em 15 minutos", "Se você não pediu para recuperar a sua conta")]
    [InlineData("es", "Tu código de recuperación de {0}", "Tu código: 042917", "caduca en 15 minutos", "Si no pediste recuperar tu cuenta")]
    public void ComposesTheLocalizedSubjectCodeValidityAndNotYouLine(string language, string subjectTemplate, string codeLine, string validity, string notYou)
    {
        EmailContent content = RecoveryCodeEmailComposer.Compose("person@example.test", language, "042917", 15);
        string subject = string.Format(CultureInfo.InvariantCulture, subjectTemplate, ProductIdentity.Current.Display);

        Assert.Equal(subject, content.Subject);
        Assert.Equal("person@example.test", content.RecipientAddress);
        Assert.Contains(codeLine, content.TextBody, StringComparison.Ordinal);
        Assert.Contains(WebUtility.HtmlEncode(codeLine), content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains(validity, content.TextBody, StringComparison.Ordinal);
        Assert.Contains(WebUtility.HtmlEncode(validity), content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains(notYou, content.TextBody, StringComparison.Ordinal);
        Assert.Contains($"lang=\"{language}\"", content.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public void TheEmailHasNoLinkAtAll()
    {
        foreach (string language in SupportedLanguage.All)
        {
            EmailContent content = RecoveryCodeEmailComposer.Compose("person@example.test", language, "042917", 15);

            Assert.DoesNotContain("http", content.TextBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("http", content.HtmlBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("href", content.HtmlBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("person@example.test", content.TextBody, StringComparison.Ordinal);
            Assert.DoesNotContain("person@example.test", content.HtmlBody, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EverySupportedLanguageHasEveryKeyAndADistinctSubject()
    {
        string[] subjects = [.. SupportedLanguage.All.Select(language => RecoveryCodeEmailComposer.Compose("person@example.test", language, "042917", 15).Subject)];

        Assert.Equal(SupportedLanguage.All.Count, subjects.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void TheCodeIsTheOnlyNumberOfSixDigits()
    {
        EmailContent content = RecoveryCodeEmailComposer.Compose("person@example.test", "en", "042917", 15);

        string[] words = content.TextBody.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);

        _ = Assert.Single(words, word => word.Length == 6 && word.All(char.IsAsciiDigit));
        Assert.Contains(WebUtility.HtmlEncode("042917"), content.HtmlBody, StringComparison.Ordinal);
    }
}