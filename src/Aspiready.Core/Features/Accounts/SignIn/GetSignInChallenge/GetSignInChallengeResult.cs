namespace Aspiready.Core.Features.Accounts.SignIn.GetSignInChallenge;

public sealed record GetSignInChallengeResult(GetSignInChallengeOutcome Outcome, int AttemptsRemaining, DateTimeOffset? ExpiresAt)
{
    public static GetSignInChallengeResult Invalid { get; } = new(GetSignInChallengeOutcome.Invalid, AttemptsRemaining: 0, ExpiresAt: null);
}