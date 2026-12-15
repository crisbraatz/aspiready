namespace Aspiready.Core.Features.Accounts.Deletion.DeleteAccount;

public enum DeleteAccountOutcome
{
    Deleted,
    AccountNotFound,
    EmailMismatch,
    Blocked,
    GrantInvalid,
}