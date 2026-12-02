using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Invitations.Installer.PrepareInstallerInvitation;

namespace Aspiready.Tests.Features.Invitations.Installer.PrepareInstallerInvitation;

[Trait("Category", "Unit")]
public sealed class InstallerInvitationLanguageTests
{
    [Theory]
    [InlineData("single", "pt-BR", "es", "pt-BR")]
    [InlineData("single", "en", null, "en")]
    [InlineData("multi", "pt-BR", "es", "es")]
    [InlineData("multi", "es", "pt-BR", "pt-BR")]
    [InlineData("multi", "es", null, "en")]
    [InlineData("multi", "es", "", "en")]
    [InlineData("multi", "es", "fr", "en")]
    public void LanguageFollowsTheLocalizationMode(string mode, string singleModeLanguage, string? installerLanguage, string expected)
    {
        string language = InstallerInvitationLanguage.Resolve(mode, singleModeLanguage, installerLanguage);

        Assert.Equal(expected, language);
    }

    [Fact]
    public void EverySupportedLanguageIsKnown()
    {
        Assert.All(SupportedLanguage.All, language => Assert.True(SupportedLanguage.IsSupported(language)));
        Assert.False(SupportedLanguage.IsSupported("EN"));
    }
}