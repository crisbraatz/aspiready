namespace Aspiready.Core.Features.Accounts.SignIn.SignInWithPasskey;

public enum SignInWithPasskeyOutcome
{
    SignedIn,
    TotpRequired,
    Failed,
}