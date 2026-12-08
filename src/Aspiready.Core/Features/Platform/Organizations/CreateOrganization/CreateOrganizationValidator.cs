using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;

using FluentValidation;

namespace Aspiready.Core.Features.Platform.Organizations.CreateOrganization;

public sealed class CreateOrganizationValidator : AbstractValidator<CreateOrganizationCommand>
{
    public const string LanguageCode = "language.unsupported";

    public CreateOrganizationValidator()
    {
        _ = RuleFor(command => command.Name).MustBeOrganizationName();

        _ = RuleFor(command => command.ResponsibleEmail)
            .Must(InvitationEmail.IsValid)
            .WithErrorCode(InvitationEmail.FormatCode);

        _ = RuleFor(command => command.Language)
            .Must(SupportedLanguage.IsSupported)
            .WithErrorCode(LanguageCode);
    }
}