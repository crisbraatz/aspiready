using FluentValidation;

namespace Aspiready.Core.Features.Organizations;

public static class OrganizationNameRules
{
    public const string RequiredCode = "organization.name.required";

    public const string TooLongCode = "organization.name.tooLong";

    public const string InvalidCode = "organization.name.invalid";

    public static IRuleBuilderOptions<TTarget, string> MustBeOrganizationName<TTarget>(this IRuleBuilderInitial<TTarget, string> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Cascade(CascadeMode.Stop)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithErrorCode(RequiredCode)
            .Must(name => OrganizationName.Clean(name).Length <= OrganizationName.MaxLength)
            .WithErrorCode(TooLongCode)
            .Must(name => !OrganizationName.HasForbiddenCharacter(name))
            .WithErrorCode(InvalidCode);
    }
}