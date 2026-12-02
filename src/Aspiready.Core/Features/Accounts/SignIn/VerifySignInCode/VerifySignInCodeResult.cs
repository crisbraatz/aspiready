namespace Aspiready.Core.Features.Accounts.SignIn.VerifySignInCode;

public sealed record VerifySignInCodeResult(VerifySignInCodeOutcome Outcome, int AttemptsRemaining, Guid? AccountId, Guid? SessionId, string? SessionToken)
{
    public static VerifySignInCodeResult ChallengeInvalid { get; } = new(VerifySignInCodeOutcome.ChallengeInvalid, AttemptsRemaining: 0, AccountId: null, SessionId: null, SessionToken: null);

    public static VerifySignInCodeResult CodeMalformed { get; } = new(VerifySignInCodeOutcome.CodeMalformed, AttemptsRemaining: 0, AccountId: null, SessionId: null, SessionToken: null);

    public static VerifySignInCodeResult CodeInvalid(int attemptsRemaining)
    {
        return new VerifySignInCodeResult(VerifySignInCodeOutcome.CodeInvalid, attemptsRemaining, AccountId: null, SessionId: null, SessionToken: null);
    }
}