using FluentValidation;

namespace Aspiready.Core.Features.Organizations.Settings.RenameOrganization;

public sealed class RenameOrganizationValidator : AbstractValidator<RenameOrganizationCommand>
{
    public RenameOrganizationValidator()
    {
        _ = RuleFor(command => command.Name).MustBeOrganizationName();
    }
}