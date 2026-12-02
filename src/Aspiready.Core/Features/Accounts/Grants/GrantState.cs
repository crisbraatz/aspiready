namespace Aspiready.Core.Features.Accounts.Grants;

public enum GrantState
{
    Pending,
    PasskeyVerified,
    Granted,
    Consumed,
    Failed,
}