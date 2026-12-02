using Aspiready.Core.Common.Localization;

using FluentValidation;

namespace Aspiready.Core.Features.Invitations.Installer.PrepareInstallerInvitation;

public sealed class PrepareInstallerInvitationValidator : AbstractValidator<PrepareInstallerInvitationCommand>
{
    public PrepareInstallerInvitationValidator()
    {
        _ = RuleFor(command => command.Email)
            .NotEmpty()
            .MaximumLength(InvitationConfiguration.EmailMaxLength)
            .EmailAddress();

        _ = RuleFor(command => command.Language)
            .Must(SupportedLanguage.IsSupported);
    }
}