using Aspiready.Core.Features.Accounts;

namespace Aspiready.Core.Common.Localization;

public static class AccountEmailLanguage
{
    public static string Choose(LocalizationOptions localization, Account account)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(account);

        return string.Equals(localization.Mode, LocalizationMode.SingleLanguage, StringComparison.Ordinal)
            ? localization.Language
            : account.Language;
    }
}