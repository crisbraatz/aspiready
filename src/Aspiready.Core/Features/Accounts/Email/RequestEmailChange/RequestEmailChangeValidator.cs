using System.Diagnostics.CodeAnalysis;
using System.Net.Mail;

using FluentValidation;

namespace Aspiready.Core.Features.Accounts.Email.RequestEmailChange;

public sealed class RequestEmailChangeValidator : AbstractValidator<RequestEmailChangeCommand>
{
    public const string InvalidCode = "emailChange.email.format";

    public const int EmailMaxLength = 256;

    public RequestEmailChangeValidator()
    {
        _ = RuleFor(command => command.Email)
            .Must(IsValidAddress)
            .WithErrorCode(InvalidCode);
    }

    public static bool IsValidAddress([NotNullWhen(true)] string? email)
    {
        return email is { Length: > 0 and <= EmailMaxLength }
            && !email.Any(char.IsControl)
            && MailAddress.TryCreate(email, out MailAddress? address)
            && string.Equals(address.Address, email, StringComparison.Ordinal);
    }
}