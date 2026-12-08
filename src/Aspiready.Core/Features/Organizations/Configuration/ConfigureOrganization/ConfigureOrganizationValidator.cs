using FluentValidation;

namespace Aspiready.Core.Features.Organizations.Configuration.ConfigureOrganization;

public sealed class ConfigureOrganizationValidator : AbstractValidator<ConfigureOrganizationCommand>
{
    public ConfigureOrganizationValidator()
    {
        _ = RuleFor(command => command.Name).MustBeOrganizationName();
    }
}