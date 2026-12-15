using FluentValidation;

namespace Aspiready.Core.Features.Accounts.Preferences.ChangeAppearance;

public sealed class ChangeAppearanceValidator : AbstractValidator<ChangeAppearanceCommand>
{
    public const string UnsupportedCode = "account.appearance.unsupported";

    public ChangeAppearanceValidator()
    {
        _ = RuleFor(command => command.Appearance)
            .Must(appearance => Enum.GetNames<AccountAppearance>().Contains(appearance, StringComparer.Ordinal))
            .WithErrorCode(UnsupportedCode);
    }
}