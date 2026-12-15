using FluentValidation;

namespace Aspiready.Core.Features.Accounts.Email.ConfirmEmailChange;

public sealed class ConfirmEmailChangeValidator : AbstractValidator<ConfirmEmailChangeCommand>
{
    public const string InvalidCode = "emailChange.codeInvalid";

    public ConfirmEmailChangeValidator()
    {
        _ = RuleFor(command => command.Code)
            .Must(code => EmailChangeCode.Normalize(code) is not null)
            .WithErrorCode(InvalidCode);
    }
}