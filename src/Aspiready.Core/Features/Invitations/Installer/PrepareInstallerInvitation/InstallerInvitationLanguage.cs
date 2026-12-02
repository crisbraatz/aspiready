using Aspiready.Core.Common.Localization;

namespace Aspiready.Core.Features.Invitations.Installer.PrepareInstallerInvitation;

public static class InstallerInvitationLanguage
{
    public static string Resolve(string mode, string singleModeLanguage, string? installerLanguage)
    {
        return string.Equals(mode, LocalizationMode.SingleLanguage, StringComparison.Ordinal)
            ? singleModeLanguage
            : SupportedLanguage.IsSupported(installerLanguage) ? installerLanguage! : SupportedLanguage.English;
    }
}