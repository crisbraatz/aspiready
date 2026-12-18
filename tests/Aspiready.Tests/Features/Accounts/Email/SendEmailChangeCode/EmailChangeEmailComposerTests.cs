using System.Globalization;
using System.Net;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts.Email.SendEmailChangeCode;

namespace Aspiready.Tests.Features.Accounts.Email.SendEmailChangeCode;

[Trait("Category", "Unit")]
public sealed class EmailChangeEmailComposerTests
{
    [Theory]
    [InlineData("en", "Confirm your new {0} e-mail address", "Your code: 042917", "expires in 15 minutes", "If you did not ask for this change")]
    [InlineData("pt-BR", "Confirme seu novo e-mail do {0}", "Seu código: 042917", "expira em 15 minutos", "Se você não pediu esta alteração")]
    [InlineData("es", "Confirma tu nuevo correo electrónico de {0}", "Tu código: 042917", "caduca en 15 minutos", "Si no pediste este cambio")]
    public void ComposesTheLocalizedCodeEmail(string language, string subjectTemplate, string codeLine, string validity, string notYou)
    {
        EmailContent content = EmailChangeEmailComposer.ComposeCode("new@example.test", language, "042917", 15);
        string subject = string.Format(CultureInfo.InvariantCulture, subjectTemplate, ProductIdentity.Current.Display);

        Assert.Equal(subject, content.Subject);
        Assert.Equal("new@example.test", content.RecipientAddress);
        Assert.Contains(codeLine, content.TextBody, StringComparison.Ordinal);
        Assert.Contains(WebUtility.HtmlEncode(codeLine), content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains(validity, content.TextBody, StringComparison.Ordinal);
        Assert.Contains(WebUtility.HtmlEncode(notYou), content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains($"lang=\"{language}\"", content.HtmlBody, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "About your request to use this e-mail address on {0}", "of an account on {0}, but this address already has an account")]
    [InlineData("pt-BR", "Sobre o pedido para usar este e-mail no {0}", "já tem uma conta")]
    [InlineData("es", "Sobre la solicitud de usar este correo electrónico en {0}", "ya tiene una cuenta")]
    public void ComposesTheLocalizedAddressInUseNoticeWithoutACode(string language, string subjectTemplate, string bodyTemplate)
    {
        EmailContent content = EmailChangeEmailComposer.ComposeAddressInUse("taken@example.test", language);
        string subject = string.Format(CultureInfo.InvariantCulture, subjectTemplate, ProductIdentity.Current.Display);
        string body = string.Format(CultureInfo.InvariantCulture, bodyTemplate, ProductIdentity.Current.Display);

        Assert.Equal(subject, content.Subject);
        Assert.Equal("taken@example.test", content.RecipientAddress);
        Assert.Contains(body, content.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain(content.TextBody.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries), word => word.Length == 6 && word.All(char.IsAsciiDigit));
    }

    [Fact]
    public void NeitherEmailHasALinkOrRepeatsTheAddress()
    {
        foreach (string language in SupportedLanguage.All)
        {
            foreach (EmailContent content in new[] { EmailChangeEmailComposer.ComposeCode("person@example.test", language, "042917", 15), EmailChangeEmailComposer.ComposeAddressInUse("person@example.test", language) })
            {
                Assert.DoesNotContain("http", content.TextBody, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("href", content.HtmlBody, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("person@example.test", content.Subject, StringComparison.Ordinal);
                Assert.DoesNotContain("person@example.test", content.TextBody, StringComparison.Ordinal);
                Assert.DoesNotContain("person@example.test", content.HtmlBody, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void EverySupportedLanguageHasEveryKeyAndDistinctSubjects()
    {
        string[] codeSubjects = [.. SupportedLanguage.All.Select(language => EmailChangeEmailComposer.ComposeCode("p@example.test", language, "042917", 15).Subject)];
        string[] noticeSubjects = [.. SupportedLanguage.All.Select(language => EmailChangeEmailComposer.ComposeAddressInUse("p@example.test", language).Subject)];

        Assert.Equal(SupportedLanguage.All.Count, codeSubjects.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(SupportedLanguage.All.Count, noticeSubjects.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void TheCodeIsTheOnlyNumberOfSixDigitsAndIsEncodedInTheHtml()
    {
        EmailContent content = EmailChangeEmailComposer.ComposeCode("p@example.test", "en", "042917", 15);

        string[] words = content.TextBody.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);

        _ = Assert.Single(words, word => word.Length == 6 && word.All(char.IsAsciiDigit));
        Assert.Contains(WebUtility.HtmlEncode("042917"), content.HtmlBody, StringComparison.Ordinal);
    }
}