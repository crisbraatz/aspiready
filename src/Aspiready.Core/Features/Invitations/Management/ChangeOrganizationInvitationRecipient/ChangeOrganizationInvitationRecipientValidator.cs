using Aspiready.Core.Common.Localization;

using FluentValidation;

namespace Aspiready.Core.Features.Invitations.Management.ChangeOrganizationInvitationRecipient;

public sealed class ChangeOrganizationInvitationRecipientValidator : AbstractValidator<ChangeOrganizationInvitationRecipientCommand>
{
    public const string LanguageCode = "language.unsupported";

    public ChangeOrganizationInvitationRecipientValidator()
    {
        _ = RuleFor(command => command.Email)
            .Must(InvitationEmail.IsValid)
            .WithErrorCode(InvitationEmail.FormatCode);

        _ = RuleFor(command => command.Language)
            .Must(SupportedLanguage.IsSupported)
            .WithErrorCode(LanguageCode);
    }
}