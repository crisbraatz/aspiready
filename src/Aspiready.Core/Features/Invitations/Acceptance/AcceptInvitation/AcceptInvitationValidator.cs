using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts;

using FluentValidation;

namespace Aspiready.Core.Features.Invitations.Acceptance.AcceptInvitation;

public sealed class AcceptInvitationValidator : AbstractValidator<AcceptInvitationCommand>
{
    public AcceptInvitationValidator()
    {
        _ = RuleFor(command => command.Name).MustBeAccountName();

        _ = RuleFor(command => command.Language)
            .Must(language => language is null || SupportedLanguage.IsSupported(language));

        _ = RuleFor(command => command.Passkey).NotNull();
    }
}