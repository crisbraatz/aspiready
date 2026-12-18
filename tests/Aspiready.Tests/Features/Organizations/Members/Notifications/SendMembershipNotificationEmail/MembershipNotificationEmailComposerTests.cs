using System.Globalization;
using System.Net;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Organizations.Members.Notifications.SendMembershipNotificationEmail;

using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Features.Organizations.Members.Notifications.SendMembershipNotificationEmail;

[Trait("Category", "Unit")]
public sealed class MembershipNotificationEmailComposerTests
{
    private static readonly DateTimeOffset OccurredAt = new(2026, 12, 2, 14, 5, 0, TimeSpan.FromHours(-3));

    private static MembershipNotificationEmailComposer Composer { get; } = new(Options.Create(new SiteOptions { PublicUrl = new Uri("https://aspiready.example.test/ignored/path") }));

    [Theory]
    [InlineData("en", MembershipNotificationKind.RoleChanged, MembershipRole.Administrator, "Your role in Acme Learning on {0} is now administrator.")]
    [InlineData("en", MembershipNotificationKind.RoleChanged, MembershipRole.Member, "Your role in Acme Learning on {0} is now member.")]
    [InlineData("en", MembershipNotificationKind.Blocked, MembershipRole.Member, "Your access to Acme Learning on {0} was blocked.")]
    [InlineData("en", MembershipNotificationKind.Unblocked, MembershipRole.Member, "Your access to Acme Learning on {0} was restored.")]
    [InlineData("en", MembershipNotificationKind.Removed, MembershipRole.Member, "You were removed from Acme Learning on {0}.")]
    [InlineData("en", MembershipNotificationKind.MemberAccountDeleted, MembershipRole.Administrator, "A member of Acme Learning on {0} deleted their account and is no longer part of the organization.")]
    [InlineData("pt-BR", MembershipNotificationKind.MemberAccountDeleted, MembershipRole.Administrator, "Um membro de Acme Learning no {0} excluiu a conta e não faz mais parte da organização.")]
    [InlineData("es", MembershipNotificationKind.MemberAccountDeleted, MembershipRole.Administrator, "Un miembro de Acme Learning en {0} eliminó su cuenta y ya no forma parte de la organización.")]
    [InlineData("pt-BR", MembershipNotificationKind.RoleChanged, MembershipRole.Administrator, "Seu papel em Acme Learning no {0} agora é administrador(a).")]
    [InlineData("pt-BR", MembershipNotificationKind.RoleChanged, MembershipRole.Member, "Seu papel em Acme Learning no {0} agora é membro.")]
    [InlineData("pt-BR", MembershipNotificationKind.Blocked, MembershipRole.Member, "Seu acesso a Acme Learning no {0} foi bloqueado.")]
    [InlineData("pt-BR", MembershipNotificationKind.Unblocked, MembershipRole.Member, "Seu acesso a Acme Learning no {0} foi restaurado.")]
    [InlineData("pt-BR", MembershipNotificationKind.Removed, MembershipRole.Member, "Você foi removido de Acme Learning no {0}.")]
    [InlineData("es", MembershipNotificationKind.RoleChanged, MembershipRole.Administrator, "Tu rol en Acme Learning en {0} ahora es administrador.")]
    [InlineData("es", MembershipNotificationKind.RoleChanged, MembershipRole.Member, "Tu rol en Acme Learning en {0} ahora es miembro.")]
    [InlineData("es", MembershipNotificationKind.Blocked, MembershipRole.Member, "Tu acceso a Acme Learning en {0} fue bloqueado.")]
    [InlineData("es", MembershipNotificationKind.Unblocked, MembershipRole.Member, "Tu acceso a Acme Learning en {0} fue restablecido.")]
    [InlineData("es", MembershipNotificationKind.Removed, MembershipRole.Member, "Fuiste eliminado de Acme Learning en {0}.")]
    public void NamesTheOrganizationAndWhatChangedInEveryLanguageAndKind(string language, MembershipNotificationKind kind, MembershipRole role, string noticeTemplate)
    {
        EmailContent content = Composer.Compose("person@example.test", "Ana Person", language, "Acme Learning", kind, role, OccurredAt);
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
        EmailContent content = Composer.Compose("person@example.test", "Ana Person", "es", "Acme", MembershipNotificationKind.Blocked, MembershipRole.Member, OccurredAt);

        Assert.Contains("17:05", content.TextBody, StringComparison.Ordinal);
        Assert.Contains("UTC", content.TextBody, StringComparison.Ordinal);
        Assert.Contains("https://aspiready.example.test/es/", content.TextBody, StringComparison.Ordinal);
        Assert.Contains("href=\"https://aspiready.example.test/es/\"", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("token", content.TextBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ignored/path", content.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void EscapesTheOrganizationNameInHtmlAndKeepsItOutOfTheSubject()
    {
        const string name = "<script>alert(1)</script> & \"Co\"";

        EmailContent content = Composer.Compose("person@example.test", "Ana Person", "en", name, MembershipNotificationKind.Removed, MembershipRole.Member, OccurredAt);

        Assert.DoesNotContain("<script>", content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt; &amp; &quot;Co&quot;", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("script", content.Subject, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryLanguageAndKindHasItsOwnSubjectWithoutTheOrganizationName()
    {
        string[] subjects =
        [
            .. SupportedLanguage.All.SelectMany(language => Enum.GetValues<MembershipNotificationKind>()
                .Select(kind => Composer.Compose("person@example.test", "Ana Person", language, "Unique Name", kind, MembershipRole.Member, OccurredAt).Subject)),
        ];

        Assert.Equal(SupportedLanguage.All.Count * Enum.GetValues<MembershipNotificationKind>().Length, subjects.Distinct(StringComparer.Ordinal).Count());
        Assert.All(subjects, subject => Assert.DoesNotContain("Unique Name", subject, StringComparison.Ordinal));
    }

    [Fact]
    public void CarriesNoActorDataAndBlankArgumentsAreRejected()
    {
        EmailContent content = Composer.Compose("person@example.test", "Ana Person", "en", "Acme", MembershipNotificationKind.Blocked, MembershipRole.Member, OccurredAt);

        Assert.DoesNotContain("Administrator", content.TextBody, StringComparison.Ordinal);
        _ = Assert.Throws<ArgumentException>(() => Composer.Compose("person@example.test", "Ana Person", "en", " ", MembershipNotificationKind.Blocked, MembershipRole.Member, OccurredAt));
        _ = Assert.Throws<ArgumentException>(() => Composer.Compose(" ", "Ana Person", "en", "Acme", MembershipNotificationKind.Blocked, MembershipRole.Member, OccurredAt));
    }

    [Fact]
    public void TheAdministratorNoticeOfADeletedAccountNamesNoPersonAndHasItsOwnSubject()
    {
        foreach (string language in SupportedLanguage.All)
        {
            EmailContent content = Composer.Compose("admin@example.test", "Ana Administrator", language, "Acme Learning", MembershipNotificationKind.MemberAccountDeleted, MembershipRole.Administrator, OccurredAt);

            Assert.DoesNotContain("deleted@example.test", content.TextBody, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Acme Learning", content.TextBody, StringComparison.Ordinal);
            Assert.DoesNotContain("Acme Learning", content.Subject, StringComparison.Ordinal);
        }
    }
}