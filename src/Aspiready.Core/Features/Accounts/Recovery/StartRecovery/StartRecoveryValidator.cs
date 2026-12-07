using System.Net.Mail;

using FluentValidation;

namespace Aspiready.Core.Features.Accounts.Recovery.StartRecovery;

public sealed class StartRecoveryValidator : AbstractValidator<StartRecoveryCommand>
{
    public const string InvalidCode = "recovery.email.format";

    public const int EmailMaxLength = 256;

    public StartRecoveryValidator()
    {
        _ = RuleFor(command => command.Email)
            .Must(IsValidAddress)
            .WithErrorCode(InvalidCode);
    }

    private static bool IsValidAddress(string? email)
    {
        return email is { Length: > 0 and <= EmailMaxLength }
            && MailAddress.TryCreate(email, out MailAddress? address)
            && string.Equals(address.Address, email, StringComparison.Ordinal);
    }
}