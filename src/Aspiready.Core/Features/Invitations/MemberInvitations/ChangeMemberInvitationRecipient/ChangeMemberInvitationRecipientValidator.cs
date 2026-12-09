using FluentValidation;

namespace Aspiready.Core.Features.Invitations.MemberInvitations.ChangeMemberInvitationRecipient;

public sealed class ChangeMemberInvitationRecipientValidator : AbstractValidator<ChangeMemberInvitationRecipientCommand>
{
    public ChangeMemberInvitationRecipientValidator()
    {
        _ = RuleFor(command => command.Email)
            .Must(InvitationEmail.IsValid)
            .WithErrorCode(InvitationEmail.FormatCode);
    }
}