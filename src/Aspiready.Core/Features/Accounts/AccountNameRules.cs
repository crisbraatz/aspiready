using Aspiready.Core.Common.Text;

using FluentValidation;

namespace Aspiready.Core.Features.Accounts;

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
            .Must(name => Whitespace.Collapse(name).Length <= AccountConfiguration.NameMaxLength)
            .WithErrorCode(TooLongCode);
    }
}