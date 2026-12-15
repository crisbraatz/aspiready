using FluentValidation;

namespace Aspiready.Core.Features.Accounts.Profile.ChangeName;

public sealed class ChangeNameValidator : AbstractValidator<ChangeNameCommand>
{
    public ChangeNameValidator()
    {
        _ = RuleFor(command => command.Name).MustBeAccountName();
    }
}