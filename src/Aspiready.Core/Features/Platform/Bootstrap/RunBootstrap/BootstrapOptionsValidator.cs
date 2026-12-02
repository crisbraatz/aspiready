using System.Net.Mail;

using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Invitations;

using FluentValidation;

namespace Aspiready.Core.Features.Platform.Bootstrap.RunBootstrap;

public sealed class BootstrapOptionsValidator : AbstractValidator<BootstrapOptions>
{
    public const string InstallerRuleSet = "Installer";

    public const string InstallerEmailSetting = "Bootstrap__InstallerEmail";

    public const string InstallerLanguageSetting = "Bootstrap__InstallerLanguage";

    public BootstrapOptionsValidator()
    {
        _ = RuleFor(options => options.InstallerLanguage)
            .Must(language => string.IsNullOrEmpty(language) || SupportedLanguage.IsSupported(language))
            .WithMessage($"{InstallerLanguageSetting} must be one of {string.Join(", ", SupportedLanguage.All)}.");

        RuleSet(InstallerRuleSet, () => _ = RuleFor(options => options.InstallerEmail)
            .Must(IsValidEmail)
            .WithMessage($"{InstallerEmailSetting} is missing or is not a valid e-mail address. Set it to the address that receives the installer invitation."));
    }

    private static bool IsValidEmail(string? email)
    {
        return !string.IsNullOrWhiteSpace(email)
            && email.Length <= InvitationConfiguration.EmailMaxLength
            && MailAddress.TryCreate(email, out MailAddress? address)
            && string.Equals(address.Address, email.Trim(), StringComparison.Ordinal);
    }
}