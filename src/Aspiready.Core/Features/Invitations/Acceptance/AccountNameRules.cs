using Aspiready.Core.Features.Accounts;

using FluentValidation;

namespace Aspiready.Core.Features.Invitations.Acceptance;

public static class AccountNameRules
{
    public const string RequiredCode = "account.name.required";

    public const string TooLongCode = "account.name.tooLong";

    public static IRuleBuilderOptions<TTarget, string> MustBeAccountName<TTarget>(this IRuleBuilderInitial<TTarget, string> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Cascade(CascadeMode.Stop)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithErrorCode(RequiredCode)
            .Must(name => name.Trim().Length <= AccountConfiguration.NameMaxLength)
            .WithErrorCode(TooLongCode);
    }
}