using Aspiready.Core.Common.Localization;

using FluentValidation;

namespace Aspiready.Core.Features.Invitations.Acceptance.AcceptInstallerInvitation;

public sealed class AcceptInstallerInvitationValidator : AbstractValidator<AcceptInstallerInvitationCommand>
{
    public AcceptInstallerInvitationValidator()
    {
        _ = RuleFor(command => command.Name).MustBeAccountName();

        _ = RuleFor(command => command.Language)
            .Must(language => language is null || SupportedLanguage.IsSupported(language));

        _ = RuleFor(command => command.Passkey).NotNull();
    }
}