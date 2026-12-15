using FluentValidation;

namespace Aspiready.Core.Features.Accounts.Preferences.ChangeLanguage;

public sealed class ChangeLanguageValidator : AbstractValidator<ChangeLanguageCommand>
{
    public const string UnsupportedCode = "account.language.unsupported";

    public ChangeLanguageValidator()
    {
        _ = RuleFor(command => command.Language)
            .Must((command, language) => command.AllowedLanguages.Contains(language, StringComparer.Ordinal))
            .WithErrorCode(UnsupportedCode);
    }
}