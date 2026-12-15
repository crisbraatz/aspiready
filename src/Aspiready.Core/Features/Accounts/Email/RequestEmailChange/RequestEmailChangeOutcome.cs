namespace Aspiready.Core.Features.Accounts.Email.RequestEmailChange;

public enum RequestEmailChangeOutcome
{
    Requested,
    SameAddress,
    NoticePending,
    GrantInvalid,
}