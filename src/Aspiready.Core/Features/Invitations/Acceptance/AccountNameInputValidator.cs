using Aspiready.Core.Features.Accounts;


using FluentValidation;

namespace Aspiready.Core.Features.Invitations.Acceptance;

public sealed class AccountNameInputValidator : AbstractValidator<AccountNameInput>
{
    public AccountNameInputValidator()
    {
        _ = RuleFor(input => input.Name).MustBeAccountName();
    }
}