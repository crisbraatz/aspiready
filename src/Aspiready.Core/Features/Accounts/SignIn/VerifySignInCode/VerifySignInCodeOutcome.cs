namespace Aspiready.Core.Features.Accounts.SignIn.VerifySignInCode;

public enum VerifySignInCodeOutcome
{
    SignedIn,
    CodeInvalid,
    CodeMalformed,
    ChallengeInvalid,
}