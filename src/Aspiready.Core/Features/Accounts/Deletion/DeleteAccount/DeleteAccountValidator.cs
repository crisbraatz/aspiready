using Aspiready.Core.Features.Accounts.Email.RequestEmailChange;

using FluentValidation;

namespace Aspiready.Core.Features.Accounts.Deletion.DeleteAccount;

public sealed class DeleteAccountValidator : AbstractValidator<DeleteAccountCommand>
{
    public const string MismatchCode = "account.deletion.emailMismatch";

    public DeleteAccountValidator()
    {
        _ = RuleFor(command => command.Email)
            .Must(email => email is { Length: > 0 and <= RequestEmailChangeValidator.EmailMaxLength })
            .WithErrorCode(MismatchCode);
    }
}