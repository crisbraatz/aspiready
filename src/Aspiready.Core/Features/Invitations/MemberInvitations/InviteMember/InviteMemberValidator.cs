using Aspiready.Core.Common.Localization;

using FluentValidation;

namespace Aspiready.Core.Features.Invitations.MemberInvitations.InviteMember;

public sealed class InviteMemberValidator : AbstractValidator<InviteMemberCommand>
{
    public const string RoleCode = "invitation.role.invalid";

    public const string LanguageCode = "language.unsupported";

    public InviteMemberValidator()
    {
        _ = RuleFor(command => command.Email)
            .Must(InvitationEmail.IsValid)
            .WithErrorCode(InvitationEmail.FormatCode);

        _ = RuleFor(command => command.Role)
            .IsInEnum()
            .WithErrorCode(RoleCode);

        _ = RuleFor(command => command.Language)
            .Must(SupportedLanguage.IsSupported)
            .WithErrorCode(LanguageCode);
    }
}