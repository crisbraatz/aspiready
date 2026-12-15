using Aspiready.Core.Features.Accounts;

namespace Aspiready.Core.Common.Localization;

public static class AccountEmailLanguage
{
    public static string Choose(LocalizationOptions localization, Account account)
    {
        ArgumentNullException.ThrowIfNull(account);

        return Choose(localization, account.Language);
    }

    public static string Choose(LocalizationOptions localization, string accountLanguage)
    {
        ArgumentNullException.ThrowIfNull(localization);

        return string.Equals(localization.Mode, LocalizationMode.SingleLanguage, StringComparison.Ordinal)
            ? localization.Language
            : accountLanguage;
    }
}