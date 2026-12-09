using FluentValidation;

namespace Aspiready.Core.Features.Accounts.Grants.BeginGrant;

public sealed class BeginGrantValidator : AbstractValidator<BeginGrantCommand>
{
    public const string InvalidCode = "validation.failed";

    public BeginGrantValidator()
    {
        _ = RuleFor(command => command.Action)
            .Must(SensitiveOperations.IsKnown)
            .WithErrorCode(InvalidCode);

        _ = RuleFor(command => command.ResourceId)
            .MaximumLength(SensitiveOperationGrantConfiguration.ResourceIdMaxLength)
            .WithErrorCode(InvalidCode);

        _ = RuleFor(command => command.ResourceId)
            .Must(resourceId => Guid.TryParseExact(resourceId, "D", out Guid parsed) && parsed != Guid.Empty)
            .When(command => SensitiveOperations.IsPlatformAdministratorChange(command.Action))
            .WithErrorCode(InvalidCode);
    }
}