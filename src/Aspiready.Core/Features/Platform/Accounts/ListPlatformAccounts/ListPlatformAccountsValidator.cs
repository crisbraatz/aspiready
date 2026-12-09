using FluentValidation;

namespace Aspiready.Core.Features.Platform.Accounts.ListPlatformAccounts;

public sealed class ListPlatformAccountsValidator : AbstractValidator<ListPlatformAccountsQuery>
{
    public const int SearchMaxLength = 100;

    public const string SearchTooLongCode = "platform.search.tooLong";

    public ListPlatformAccountsValidator()
    {
        _ = RuleFor(query => query.Search)
            .MaximumLength(SearchMaxLength)
            .WithErrorCode(SearchTooLongCode);
    }
}